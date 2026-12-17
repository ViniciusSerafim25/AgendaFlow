using System.Globalization;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Application.Agenda;
using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Dashboard;

/// <summary>
/// Números do mês para o dono. As contas são agrupadas no banco (índice (EmpresaId, Inicio)); o que cada estado
/// significa fica em <see cref="Indicadores"/>.
/// </summary>
public sealed class ServicoDashboard(IAppDbContext db, IEmpresaAtual empresa, TimeProvider relogio)
{
    public const int ServicosNoRanking = 5;
    private readonly LeitorDeAgenda leitor = new(db, empresa);

    /// <param name="mes">"aaaa-mm"; vazio = mês atual no fuso da empresa.</param>
    public async Task<ResumoDoMes> MesAsync(string? mes, CancellationToken ct)
    {
        var fuso = await leitor.FusoAsync(ct);
        var primeiro = string.IsNullOrWhiteSpace(mes)
            ? MesAtual(fuso)
            : DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d
                : throw new ValidacaoException(new Dictionary<string, string[]> { ["mes"] = ["Use o formato aaaa-mm."] });

        var atual = Periodo(primeiro, fuso);
        var anterior = Periodo(primeiro.AddMonths(-1), fuso);

        var numerosAtual = Indicadores.Somar(await GruposAsync(atual, ct));
        var numerosAnterior = Indicadores.Somar(await GruposAsync(anterior, ct));

        var noMes = db.Agendamentos.AsNoTracking().Where(a => a.Inicio >= atual.Inicio && a.Inicio < atual.Fim);

        var porProfissional = await noMes
            .GroupBy(a => a.ProfissionalId)
            .Select(g => new
            {
                Id = g.Key,
                Atendimentos = g.Count(a => a.Status != StatusAgendamento.Cancelado),
                Faturamento = g.Where(a => a.Status == StatusAgendamento.Concluido).Sum(a => (decimal?)a.Preco) ?? 0,
            })
            .ToListAsync(ct);
        var porServico = await noMes
            .Where(a => a.Status != StatusAgendamento.Cancelado)
            .GroupBy(a => a.ServicoId)
            .Select(g => new { Id = g.Key, Quantidade = g.Count() })
            .OrderByDescending(x => x.Quantidade).ThenBy(x => x.Id)
            .Take(ServicosNoRanking)
            .ToListAsync(ct);

        // Nomes à parte: inclui profissionais e serviços desativados, que continuam no histórico.
        var idsProfissionais = porProfissional.Select(p => p.Id).ToList();
        var nomesProfissionais = await db.Profissionais.Where(p => idsProfissionais.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Nome, ct);
        var idsServicos = porServico.Select(s => s.Id).ToList();
        var nomesServicos = await db.Servicos.Where(s => idsServicos.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Nome, ct);

        return new ResumoDoMes(
            primeiro.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            numerosAtual, numerosAnterior,
            [.. porProfissional
                .Where(p => p.Atendimentos > 0)
                .Select(p => new NumerosDoProfissional(p.Id, nomesProfissionais.GetValueOrDefault(p.Id, "?"), p.Atendimentos, p.Faturamento))
                .OrderByDescending(p => p.Atendimentos).ThenBy(p => p.Nome)],
            [.. porServico.Select(s => new ServicoProcurado(s.Id, nomesServicos.GetValueOrDefault(s.Id, "?"), s.Quantidade))]);
    }

    private async Task<List<Grupo>> GruposAsync(Intervalo periodo, CancellationToken ct) =>
        await db.Agendamentos.AsNoTracking()
            .Where(a => a.Inicio >= periodo.Inicio && a.Inicio < periodo.Fim)
            .GroupBy(a => new { a.Status, a.Origem })
            .Select(g => new Grupo(g.Key.Status, g.Key.Origem, g.Count(), g.Sum(a => a.Preco)))
            .ToListAsync(ct);

    private DateOnly MesAtual(TimeZoneInfo fuso)
    {
        var hoje = DateOnly.FromDateTime(HoraLocal.ParaLocal(relogio.GetUtcNow(), fuso));
        return new DateOnly(hoje.Year, hoje.Month, 1);
    }

    /// <summary>Do dia 1 às 00:00 até o dia 1 do mês seguinte, no fuso da empresa, em UTC.</summary>
    private static Intervalo Periodo(DateOnly primeiro, TimeZoneInfo fuso) =>
        new(HoraLocal.Dia(primeiro, fuso).Inicio, HoraLocal.Dia(primeiro.AddMonths(1), fuso).Inicio);
}
