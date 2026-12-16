using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Profissionais;

/// <summary>Uma faixa da grade semanal do profissional, no horário local da empresa (ex.: terça 09:00–18:00).</summary>
public sealed class HorarioTrabalho : IPertenceAEmpresa
{
    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public Guid ProfissionalId { get; private set; }
    public DayOfWeek DiaSemana { get; private set; }
    public TimeOnly Inicio { get; private set; }
    public TimeOnly Fim { get; private set; }

    private HorarioTrabalho() { } // EF Core

    internal HorarioTrabalho(Guid empresaId, Guid profissionalId, DayOfWeek dia, TimeOnly inicio, TimeOnly fim)
    {
        if (fim <= inicio)
            throw new RegraDeNegocioException("O fim do expediente precisa ser depois do início.");
        if (inicio.Minute % 5 != 0 || fim.Minute % 5 != 0 || inicio.Second != 0 || fim.Second != 0)
            throw new RegraDeNegocioException("Use horários de 5 em 5 minutos.");
        EmpresaId = empresaId;
        ProfissionalId = profissionalId;
        DiaSemana = dia;
        Inicio = inicio;
        Fim = fim;
    }
}
