namespace AgendaFlow.Domain.Comum;

/// <summary>
/// Conversão entre o horário local da empresa (o que as pessoas leem e digitam) e UTC (o que fica gravado).
/// </summary>
public static class HoraLocal
{
    public static TimeZoneInfo Fuso(string fusoIana) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(fusoIana, out var fuso)
            ? fuso
            : throw new RegraDeNegocioException("Fuso horário desconhecido.");

    /// <summary>
    /// Horário local → instante UTC. Na mudança de horário de verão: um horário que não existe (a hora "pulada")
    /// é recusado; um que acontece duas vezes fica com a primeira ocorrência.
    /// </summary>
    public static DateTimeOffset ParaUtc(DateTime local, TimeZoneInfo fuso)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (fuso.IsInvalidTime(local))
            throw new RegraDeNegocioException("Este horário não existe no fuso da empresa (mudança de horário de verão).");
        var deslocamento = fuso.IsAmbiguousTime(local)
            ? fuso.GetAmbiguousTimeOffsets(local).Max() // o maior deslocamento é a primeira ocorrência
            : fuso.GetUtcOffset(local);
        return new DateTimeOffset(local, deslocamento).ToUniversalTime();
    }

    /// <summary>Como <see cref="ParaUtc"/>, mas um horário inexistente avança para o primeiro que existe (limites da grade).</summary>
    public static DateTimeOffset ParaUtcAjustando(DateTime local, TimeZoneInfo fuso)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (fuso.IsInvalidTime(local)) local = local.AddMinutes(5);
        return ParaUtc(local, fuso);
    }

    /// <summary>Instante UTC → horário local (sem fuso, como a API devolve).</summary>
    public static DateTime ParaLocal(DateTimeOffset instante, TimeZoneInfo fuso) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(instante, fuso).DateTime, DateTimeKind.Unspecified);

    /// <summary>O dia local inteiro, em UTC: [00:00 do dia, 00:00 do dia seguinte).</summary>
    public static Intervalo Dia(DateOnly dia, TimeZoneInfo fuso) =>
        new(ParaUtcAjustando(dia.ToDateTime(TimeOnly.MinValue), fuso),
            ParaUtcAjustando(dia.AddDays(1).ToDateTime(TimeOnly.MinValue), fuso));
}
