using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Agenda;

/// <summary>Folgas, férias e feriados. Criar por cima de agendamentos é permitido: a resposta lista os afetados.</summary>
public sealed class ServicoBloqueios(IAppDbContext db, IEmpresaAtual empresa, ServicoAgenda agenda)
{
    private readonly LeitorDeAgenda leitor = new(db, empresa);

    public async Task<IReadOnlyList<BloqueioResponse>> ListarAsync(DateOnly de, DateOnly ate, Guid? profissionalId, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var (inicio, fim) = (HoraLocal.Dia(de, fuso).Inicio, HoraLocal.Dia(ate < de ? de : ate, fuso).Fim);
        var consulta = Consulta().Where(x => x.Bloqueio.Inicio < fim && x.Bloqueio.Fim > inicio);
        // Filtrando por profissional, os da empresa toda também valem para ele.
        if (profissionalId is { } p) consulta = consulta.Where(x => x.Bloqueio.ProfissionalId == null || x.Bloqueio.ProfissionalId == p);
        var itens = await consulta.OrderBy(x => x.Bloqueio.Inicio).ToListAsync(ct);
        return [.. itens.Select(x => Resposta(x.Bloqueio, x.ProfissionalNome, fuso))];
    }

    public async Task<BloqueioCriado> CriarAsync(BloqueioRequest pedido, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        string? nome = null;
        if (pedido.ProfissionalId is { } id)
            nome = await db.Profissionais.Where(p => p.Id == id).Select(p => p.Nome).FirstOrDefaultAsync(ct)
                ?? throw new ValidacaoException(new Dictionary<string, string[]> { ["profissionalId"] = ["Profissional não encontrado."] });

        var periodo = new Intervalo(HoraLocal.ParaUtc(pedido.Inicio, fuso), HoraLocal.ParaUtc(pedido.Fim, fuso));
        var bloqueio = new Bloqueio(empresa.Obrigatoria(), pedido.ProfissionalId, periodo, pedido.Motivo);
        db.Bloqueios.Add(bloqueio);
        await db.SaveChangesAsync(ct);

        // Quem já estava marcado no período (para a recepção avisar). Nada é cancelado sozinho.
        var afetados = await db.Agendamentos
            .Where(a => a.Status != StatusAgendamento.Cancelado && a.Inicio < periodo.Fim && a.OcupadoAte > periodo.Inicio
                        && (pedido.ProfissionalId == null || a.ProfissionalId == pedido.ProfissionalId))
            .OrderBy(a => a.Inicio).Select(a => a.Id).ToListAsync(ct);
        var detalhes = new List<AgendamentoResponse>(afetados.Count);
        foreach (var agendamentoId in afetados) detalhes.Add(await agenda.ObterAsync(agendamentoId, ct));

        return new BloqueioCriado(Resposta(bloqueio, nome, fuso), detalhes);
    }

    public async Task ExcluirAsync(Guid id, CancellationToken ct)
    {
        var bloqueio = await db.Bloqueios.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NaoEncontradoException("Bloqueio não encontrado.");
        db.Bloqueios.Remove(bloqueio);
        await db.SaveChangesAsync(ct);
    }

    // Inicializador (não construtor): o EF só consegue filtrar/ordenar depois de projeções assim.
    private sealed class Linha
    {
        public required Bloqueio Bloqueio { get; init; }
        public string? ProfissionalNome { get; init; }
    }

    private IQueryable<Linha> Consulta() =>
        from b in db.Bloqueios.AsNoTracking()
        join p in db.Profissionais on b.ProfissionalId equals p.Id into ps
        from p in ps.DefaultIfEmpty()
        select new Linha { Bloqueio = b, ProfissionalNome = p == null ? null : p.Nome };

    private static BloqueioResponse Resposta(Bloqueio b, string? profissionalNome, TimeZoneInfo fuso) =>
        new(b.Id, b.ProfissionalId, profissionalNome, HoraLocal.ParaLocal(b.Inicio, fuso), HoraLocal.ParaLocal(b.Fim, fuso), b.Motivo);
}
