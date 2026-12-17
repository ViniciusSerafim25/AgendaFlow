using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Agenda;

/// <summary>
/// Agendamentos pelo painel: consultar, marcar, remarcar e mudar de estado.
/// Marcar e remarcar rodam com a trava da agenda do profissional, e o horário é conferido de novo dentro dela.
/// </summary>
public sealed class ServicoAgenda(IAppDbContext db, IEmpresaAtual empresa, ITravaDeAgenda trava, TimeProvider relogio)
{
    public const int DiasMaximosNaConsulta = 62;
    private readonly LeitorDeAgenda leitor = new(db, empresa);

    public async Task<IReadOnlyList<AgendamentoResponse>> ListarAsync(DateOnly de, DateOnly ate, Guid? profissionalId, CancellationToken ct)
    {
        if (ate < de || ate.DayNumber - de.DayNumber >= DiasMaximosNaConsulta)
            throw new ValidacaoException(new Dictionary<string, string[]>
            {
                ["ate"] = [$"Informe um período de 1 a {DiasMaximosNaConsulta} dias, com o fim depois do início."],
            });
        var fuso = await leitor.FusoAsync(ct);
        var inicio = HoraLocal.Dia(de, fuso).Inicio;
        var fim = HoraLocal.Dia(ate, fuso).Fim;
        var consulta = Consulta().Where(x => x.Agendamento.Inicio >= inicio && x.Agendamento.Inicio < fim);
        if (profissionalId is { } p) consulta = consulta.Where(x => x.Agendamento.ProfissionalId == p);
        var itens = await consulta.OrderBy(x => x.Agendamento.Inicio).ToListAsync(ct);
        return [.. itens.Select(x => Resposta(x, fuso))];
    }

    /// <summary>
    /// Pedidos esperando confirmação (vêm da página pública quando a confirmação não é automática), do mais antigo
    /// para o mais novo. Inclui os que já passaram sem ninguém resolver: também precisam de alguém.
    /// </summary>
    public async Task<PendentesResponse> PendentesAsync(int limite, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var consulta = Consulta().Where(x => x.Agendamento.Status == StatusAgendamento.Pendente);
        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(x => x.Agendamento.Inicio).Take(Math.Clamp(limite, 1, 50)).ToListAsync(ct);
        return new PendentesResponse(total, [.. itens.Select(x => Resposta(x, fuso))]);
    }

    public async Task<AgendamentoResponse> ObterAsync(Guid id, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var item = await Consulta().FirstOrDefaultAsync(x => x.Agendamento.Id == id, ct) ?? throw NaoEncontrado();
        return Resposta(item, fuso);
    }

    public async Task<AgendamentoResponse> MarcarAsync(MarcarRequest pedido, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var inicio = HoraLocal.ParaUtc(pedido.Inicio, fuso);
        var empresaId = empresa.Obrigatoria();

        var id = await trava.ExecutarAsync([pedido.ProfissionalId], async ct =>
        {
            var servico = await db.Servicos.FirstOrDefaultAsync(s => s.Id == pedido.ServicoId, ct)
                ?? throw CampoInvalido("servicoId", "Serviço não encontrado.");
            if (!servico.Ativo) throw new RegraDeNegocioException("Este serviço está desativado.");
            if (!await db.Clientes.AnyAsync(c => c.Id == pedido.ClienteId, ct))
                throw CampoInvalido("clienteId", "Cliente não encontrado.");
            var profissional = await ProfissionalAsync(pedido.ProfissionalId, ct);
            if (!profissional.Faz(servico.Id)) throw new RegraDeNegocioException($"{profissional.Nome} não faz este serviço.");

            await ConferirAsync(profissional, inicio, TimeSpan.FromMinutes(servico.DuracaoMinutos), servico.TempoNaAgenda,
                fuso, ignorar: null, pedido.Encaixe, ct);

            var agendamento = new Agendamento(empresaId, pedido.ClienteId, profissional.Id, servico, inicio,
                OrigemAgendamento.Painel, jaConfirmado: true, pedido.Observacoes, relogio.GetUtcNow());
            db.Agendamentos.Add(agendamento);
            await db.SaveChangesAsync(ct);
            return agendamento.Id;
        }, ct);

        return await ObterAsync(id, ct);
    }

    /// <summary>Novo horário e/ou outro profissional. Mantém a duração e o preço da marcação original.</summary>
    public async Task<AgendamentoResponse> RemarcarAsync(Guid id, RemarcarRequest pedido, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var inicio = HoraLocal.ParaUtc(pedido.Inicio, fuso);
        var profissionalAtual = await db.Agendamentos.Where(a => a.Id == id).Select(a => (Guid?)a.ProfissionalId).FirstOrDefaultAsync(ct)
            ?? throw NaoEncontrado();

        await trava.ExecutarAsync([profissionalAtual, pedido.ProfissionalId], async ct =>
        {
            var agendamento = await CarregarAsync(id, pedido.Versao, ct);
            var profissional = await ProfissionalAsync(pedido.ProfissionalId, ct);
            if (!profissional.Faz(agendamento.ServicoId))
                throw new RegraDeNegocioException($"{profissional.Nome} não faz o serviço deste agendamento.");

            await ConferirAsync(profissional, inicio, agendamento.Fim - agendamento.Inicio, agendamento.OcupadoAte - agendamento.Inicio,
                fuso, ignorar: agendamento.Id, pedido.Encaixe, ct);

            agendamento.Remarcar(profissional.Id, inicio);
            await db.SaveChangesAsync(ct);
            return 0;
        }, ct);

        return await ObterAsync(id, ct);
    }

    public Task<AgendamentoResponse> ConfirmarAsync(Guid id, MudarEstadoRequest pedido, CancellationToken ct) =>
        MudarAsync(id, pedido.Versao, a => a.Confirmar(), ct);

    public Task<AgendamentoResponse> ConcluirAsync(Guid id, MudarEstadoRequest pedido, CancellationToken ct) =>
        MudarAsync(id, pedido.Versao, a => a.Concluir(relogio.GetUtcNow()), ct);

    public Task<AgendamentoResponse> MarcarFaltaAsync(Guid id, MudarEstadoRequest pedido, CancellationToken ct) =>
        MudarAsync(id, pedido.Versao, a => a.MarcarFalta(relogio.GetUtcNow()), ct);

    /// <summary>Cancelar libera o horário na hora (cancelados não ocupam a agenda).</summary>
    public Task<AgendamentoResponse> CancelarAsync(Guid id, CancelarRequest pedido, CancellationToken ct) =>
        MudarAsync(id, pedido.Versao, a => a.Cancelar(pedido.Motivo, relogio.GetUtcNow()), ct);

    // ---------------- apoio ----------------

    private async Task<AgendamentoResponse> MudarAsync(Guid id, byte[] versao, Action<Agendamento> mudanca, CancellationToken ct)
    {
        var agendamento = await CarregarAsync(id, versao, ct);
        mudanca(agendamento);
        await db.SaveChangesAsync(ct); // rowversion: se mudou entre a leitura e a gravação, vira 409
        return await ObterAsync(id, ct);
    }

    /// <summary>Carrega para alterar, conferindo se a tela estava com a versão atual.</summary>
    private async Task<Agendamento> CarregarAsync(Guid id, byte[] versao, CancellationToken ct)
    {
        var agendamento = await db.Agendamentos.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw NaoEncontrado();
        if (!agendamento.Versao.AsSpan().SequenceEqual(versao))
            throw new ConflitoException("Este agendamento foi alterado por outra pessoa. Recarregue e tente de novo.");
        return agendamento;
    }

    private async Task<Domain.Profissionais.Profissional> ProfissionalAsync(Guid id, CancellationToken ct)
    {
        var profissional = await db.Profissionais.Include(p => p.Servicos).Include(p => p.Horarios)
            .FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw CampoInvalido("profissionalId", "Profissional não encontrado.");
        if (!profissional.Ativo) throw new RegraDeNegocioException($"{profissional.Nome} está desativado e não recebe agendamentos.");
        return profissional;
    }

    private async Task ConferirAsync(Domain.Profissionais.Profissional profissional, DateTimeOffset inicio, TimeSpan duracao,
        TimeSpan tempoNaAgenda, TimeZoneInfo fuso, Guid? ignorar, bool encaixe, CancellationToken ct)
    {
        var periodo = new Intervalo(inicio, inicio + tempoNaAgenda);
        var agendas = await leitor.AgendasAsync([profissional], periodo, fuso, ignorar, ct);
        var regras = RegrasDeMarcacao.Painel(relogio.GetUtcNow(), encaixe);
        if (CalculadoraDisponibilidade.Conferir(inicio, duracao, tempoNaAgenda, agendas[profissional.Id], regras) is { } problema)
            throw problema.Motivo is MotivoIndisponivel.Ocupado or MotivoIndisponivel.Bloqueado
                ? new ConflitoException(problema.Mensagem)
                : new RegraDeNegocioException(problema.Mensagem);
    }

    // Inicializador (não construtor): o EF só consegue filtrar/ordenar depois de projeções assim.
    private sealed class Linha
    {
        public required Agendamento Agendamento { get; init; }
        public required string ClienteNome { get; init; }
        public required string ClienteTelefone { get; init; }
        public required string ProfissionalNome { get; init; }
        public required string ServicoNome { get; init; }
    }

    private IQueryable<Linha> Consulta() =>
        from a in db.Agendamentos.AsNoTracking()
        join c in db.Clientes on a.ClienteId equals c.Id
        join p in db.Profissionais on a.ProfissionalId equals p.Id
        join s in db.Servicos on a.ServicoId equals s.Id
        select new Linha { Agendamento = a, ClienteNome = c.Nome, ClienteTelefone = c.Telefone, ProfissionalNome = p.Nome, ServicoNome = s.Nome };

    private static AgendamentoResponse Resposta(Linha x, TimeZoneInfo fuso)
    {
        var a = x.Agendamento;
        return new AgendamentoResponse(
            a.Id, a.ClienteId, x.ClienteNome, x.ClienteTelefone, a.ProfissionalId, x.ProfissionalNome, a.ServicoId, x.ServicoNome,
            HoraLocal.ParaLocal(a.Inicio, fuso), HoraLocal.ParaLocal(a.Fim, fuso), HoraLocal.ParaLocal(a.OcupadoAte, fuso), a.Inicio,
            a.Preco, a.Status.ToString(), a.Origem.ToString(), a.Observacoes, a.MotivoCancelamento, a.Versao);
    }

    private static ValidacaoException CampoInvalido(string campo, string mensagem) =>
        new(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static NaoEncontradoException NaoEncontrado() => new("Agendamento não encontrado.");
}
