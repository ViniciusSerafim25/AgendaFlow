using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Profissionais;
using AgendaFlow.Domain.Servicos;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Application.Agenda;

/// <summary>Monta o que o calculador precisa a partir do banco: fuso da empresa, grade, bloqueios e ocupações.</summary>
internal sealed class LeitorDeAgenda(IAppDbContext db, IEmpresaAtual empresa)
{
    /// <summary>Um agendamento ocupa no máximo isto (serviço mais longo + maior intervalo depois).</summary>
    private static readonly TimeSpan OcupacaoMaxima = TimeSpan.FromMinutes(Servico.DuracaoMaxima + Servico.IntervaloMaximo);

    public async Task<TimeZoneInfo> FusoAsync(CancellationToken ct)
    {
        var id = empresa.Obrigatoria();
        var fuso = await db.Empresas.Where(e => e.Id == id).Select(e => e.FusoHorario).SingleAsync(ct);
        return HoraLocal.Fuso(fuso);
    }

    /// <summary>
    /// Agendas dos profissionais no período (UTC). <paramref name="ignorar"/> tira um agendamento da conta
    /// (o que está sendo remarcado não conflita consigo mesmo).
    /// </summary>
    public async Task<Dictionary<Guid, AgendaDoProfissional>> AgendasAsync(
        IReadOnlyCollection<Profissional> profissionais, Intervalo periodo, TimeZoneInfo fuso, Guid? ignorar, CancellationToken ct)
    {
        var ids = profissionais.Select(p => p.Id).ToList();
        var (inicio, fim) = (periodo.Inicio, periodo.Fim);
        // Limite inferior em Inicio: deixa a consulta usar o índice de ocupação (EmpresaId, ProfissionalId, Inicio).
        var inicioMinimo = inicio - OcupacaoMaxima;

        var ocupados = await db.Agendamentos
            .Where(a => ids.Contains(a.ProfissionalId) && a.Status != StatusAgendamento.Cancelado
                        && a.Inicio > inicioMinimo && a.Inicio < fim && a.OcupadoAte > inicio
                        && a.Id != ignorar)
            .Select(a => new { a.ProfissionalId, a.Inicio, a.OcupadoAte })
            .ToListAsync(ct);

        var bloqueios = await db.Bloqueios
            .Where(b => (b.ProfissionalId == null || ids.Contains(b.ProfissionalId.Value)) && b.Inicio < fim && b.Fim > inicio)
            .Select(b => new { b.ProfissionalId, b.Inicio, b.Fim })
            .ToListAsync(ct);

        return profissionais.ToDictionary(p => p.Id, p => new AgendaDoProfissional(
            fuso,
            [.. p.Horarios.Select(h => new FaixaGrade(h.DiaSemana, h.Inicio, h.Fim))],
            [.. bloqueios.Where(b => b.ProfissionalId is null || b.ProfissionalId == p.Id).Select(b => new Intervalo(b.Inicio, b.Fim))],
            [.. ocupados.Where(o => o.ProfissionalId == p.Id).Select(o => new Intervalo(o.Inicio, o.OcupadoAte))]));
    }
}
