using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Agenda;

/// <summary>
/// Período sem atendimento: férias, folga, feriado, imprevisto.
/// Sem profissional, vale para a empresa toda (ex.: feriado).
/// </summary>
public sealed class Bloqueio : IPertenceAEmpresa
{
    public const int MotivoMaximo = 200;

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    /// <summary>Null = a empresa toda.</summary>
    public Guid? ProfissionalId { get; private set; }
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset Fim { get; private set; }
    public string? Motivo { get; private set; }

    private Bloqueio() { } // EF Core

    public Bloqueio(Guid empresaId, Guid? profissionalId, Intervalo periodo, string? motivo)
    {
        if (motivo?.Length > MotivoMaximo)
            throw new RegraDeNegocioException($"O motivo pode ter até {MotivoMaximo} caracteres.");
        EmpresaId = empresaId;
        ProfissionalId = profissionalId;
        Inicio = periodo.Inicio.ToUniversalTime();
        Fim = periodo.Fim.ToUniversalTime();
        Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
    }

    public Intervalo Periodo => new(Inicio, Fim);

    /// <summary>Este bloqueio tira o profissional de atendimento?</summary>
    public bool Afeta(Guid profissionalId) => ProfissionalId is null || ProfissionalId == profissionalId;
}
