using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Clientes;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Clientes;

/// <summary>Cadastro de clientes. Tudo dentro da empresa do usuário logado (filtro global do contexto).</summary>
public sealed class ServicoClientes(IAppDbContext db, IEmpresaAtual empresa, TimeProvider relogio)
{
    /// <summary>Busca por nome, e-mail ou telefone (com ou sem máscara), em ordem alfabética.</summary>
    public async Task<Pagina<ClienteResponse>> ListarAsync(string? busca, int? pagina, int? tamanho, CancellationToken ct)
    {
        var (numero, porPagina) = Pagina<ClienteResponse>.Normalizar(pagina, tamanho);
        var consulta = db.Clientes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            var digitos = Telefone.Normalizar(termo);
            consulta = digitos.Length >= 3
                ? consulta.Where(c => c.Telefone.Contains(digitos) || c.Nome.Contains(termo))
                : consulta.Where(c => c.Nome.Contains(termo) || (c.Email != null && c.Email.Contains(termo)));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta
            .OrderBy(c => c.Nome).ThenBy(c => c.Id)
            .Skip((numero - 1) * porPagina).Take(porPagina)
            .Select(c => new ClienteResponse(c.Id, c.Nome, c.Telefone, c.Email, c.Observacoes, c.CriadoEm))
            .ToListAsync(ct);
        return new Pagina<ClienteResponse>(itens, total, numero, porPagina);
    }

    public async Task<ClienteResponse> ObterAsync(Guid id, CancellationToken ct) =>
        Resposta(await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NaoEncontrado());

    public async Task<ClienteResponse> CriarAsync(ClienteRequest pedido, CancellationToken ct)
    {
        await GarantirTelefoneLivreAsync(pedido.Telefone, ignorar: null, ct);
        var cliente = new Cliente(empresa.Obrigatoria(), pedido.Nome, pedido.Telefone, pedido.Email, relogio.GetUtcNow());
        cliente.Atualizar(pedido.Nome, pedido.Telefone, pedido.Email, pedido.Observacoes);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync(ct);
        return Resposta(cliente);
    }

    public async Task<ClienteResponse> AtualizarAsync(Guid id, ClienteRequest pedido, CancellationToken ct)
    {
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NaoEncontrado();
        await GarantirTelefoneLivreAsync(pedido.Telefone, ignorar: id, ct);
        cliente.Atualizar(pedido.Nome, pedido.Telefone, pedido.Email, pedido.Observacoes);
        await db.SaveChangesAsync(ct);
        return Resposta(cliente);
    }

    /// <summary>Só apaga quem nunca teve agendamento: o histórico da agenda não pode perder o cliente.</summary>
    public async Task ExcluirAsync(Guid id, CancellationToken ct)
    {
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NaoEncontrado();
        if (await db.Agendamentos.AnyAsync(a => a.ClienteId == id, ct))
            throw new ConflitoException("Este cliente tem agendamentos e não pode ser excluído; o histórico precisa dele.");
        db.Clientes.Remove(cliente);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Agendamentos do cliente, do mais recente para o mais antigo, e um resumo de todos eles.</summary>
    public async Task<HistoricoDoCliente> HistoricoAsync(Guid id, int? pagina, int? tamanho, CancellationToken ct)
    {
        if (!await db.Clientes.AnyAsync(c => c.Id == id, ct)) throw NaoEncontrado();
        var (numero, porPagina) = Pagina<ItemDoHistorico>.Normalizar(pagina, tamanho);
        var empresaId = empresa.Obrigatoria();
        var fuso = HoraLocal.Fuso(await db.Empresas.Where(e => e.Id == empresaId).Select(e => e.FusoHorario).SingleAsync(ct));
        var agora = relogio.GetUtcNow();
        var doCliente = db.Agendamentos.AsNoTracking().Where(a => a.ClienteId == id);

        var grupos = await doCliente.GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Quantidade = g.Count(), Soma = g.Sum(a => a.Preco) })
            .ToListAsync(ct);
        var ultimo = await doCliente.Where(a => a.Status == StatusAgendamento.Concluido)
            .MaxAsync(a => (DateTimeOffset?)a.Inicio, ct);
        var proximo = await doCliente
            .Where(a => (a.Status == StatusAgendamento.Pendente || a.Status == StatusAgendamento.Confirmado) && a.Inicio >= agora)
            .MinAsync(a => (DateTimeOffset?)a.Inicio, ct);

        int Qtd(StatusAgendamento s) => grupos.Where(g => g.Status == s).Sum(g => g.Quantidade);
        var resumo = new ResumoDoCliente(
            Qtd(StatusAgendamento.Concluido), Qtd(StatusAgendamento.NaoCompareceu), Qtd(StatusAgendamento.Cancelado),
            grupos.Where(g => g.Status == StatusAgendamento.Concluido).Sum(g => g.Soma),
            ultimo is { } u ? HoraLocal.ParaLocal(u, fuso) : null,
            proximo is { } p ? HoraLocal.ParaLocal(p, fuso) : null);

        var total = grupos.Sum(g => g.Quantidade);
        var linhas = await (
                from a in doCliente
                join pr in db.Profissionais on a.ProfissionalId equals pr.Id
                join s in db.Servicos on a.ServicoId equals s.Id
                orderby a.Inicio descending, a.Id
                select new { a.Id, a.Inicio, Servico = s.Nome, Profissional = pr.Nome, a.Status, a.Origem, a.Preco })
            .Skip((numero - 1) * porPagina).Take(porPagina)
            .ToListAsync(ct);

        var itens = linhas.Select(l => new ItemDoHistorico(
            l.Id, HoraLocal.ParaLocal(l.Inicio, fuso), l.Servico, l.Profissional, l.Status.ToString(), l.Origem.ToString(), l.Preco)).ToList();
        return new HistoricoDoCliente(resumo, new Pagina<ItemDoHistorico>(itens, total, numero, porPagina));
    }

    /// <summary>
    /// Um telefone por cliente na empresa. A resposta leva o id de quem já usa o número, para a tela oferecer
    /// abrir esse cadastro. (O índice único no banco cobre a corrida entre duas gravações simultâneas.)
    /// </summary>
    private async Task GarantirTelefoneLivreAsync(string telefone, Guid? ignorar, CancellationToken ct)
    {
        var digitos = Telefone.Normalizar(telefone);
        var dono = await db.Clientes.AsNoTracking()
            .Where(c => c.Telefone == digitos && c.Id != ignorar)
            .Select(c => new { c.Id, c.Nome })
            .FirstOrDefaultAsync(ct);
        if (dono is not null)
            throw new ConflitoException($"Este telefone já é do cliente {dono.Nome}.",
                new Dictionary<string, object?> { ["clienteId"] = dono.Id });
    }

    private static ClienteResponse Resposta(Cliente c) =>
        new(c.Id, c.Nome, c.Telefone, c.Email, c.Observacoes, c.CriadoEm);

    private static NaoEncontradoException NaoEncontrado() => new("Cliente não encontrado.");
}
