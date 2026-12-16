using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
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
