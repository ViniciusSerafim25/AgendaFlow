using AgendaFlow.Domain.Comum;

namespace AgendaFlow.Domain.Agenda;

/// <summary>Faixa da grade semanal (horário local).</summary>
public readonly record struct FaixaGrade(DayOfWeek Dia, TimeOnly Inicio, TimeOnly Fim);

/// <summary>
/// Regras de quando se pode marcar. A equipe (painel) e o cliente (página pública) têm regras diferentes;
/// o cálculo é o mesmo.
/// </summary>
public sealed record RegrasDeMarcacao(
    DateTimeOffset Agora,
    TimeSpan AntecedenciaMinima,
    TimeSpan? JanelaMaxima,
    /// <summary>Quanto no passado ainda aceita (quem acabou de chegar).</summary>
    TimeSpan ToleranciaPassado,
    /// <summary>False = "encaixe": pode marcar fora da grade (nunca por cima de agendamento ou bloqueio).</summary>
    bool ExigirGrade)
{
    public static readonly TimeSpan Passo = TimeSpan.FromMinutes(15);

    public static RegrasDeMarcacao Painel(DateTimeOffset agora, bool encaixe = false) =>
        new(agora, TimeSpan.Zero, null, TimeSpan.FromMinutes(30), ExigirGrade: !encaixe);

    public static RegrasDeMarcacao PaginaPublica(DateTimeOffset agora, int antecedenciaMinimaMinutos, int janelaMaximaDias) =>
        new(agora, TimeSpan.FromMinutes(antecedenciaMinimaMinutos), TimeSpan.FromDays(janelaMaximaDias), TimeSpan.Zero, ExigirGrade: true);
}

public enum MotivoIndisponivel { JaPassou, Antecedencia, ForaDaJanela, ForaDoExpediente, Bloqueado, Ocupado }

/// <summary>Por que não dá para marcar naquele horário, com a mensagem para mostrar.</summary>
public sealed record Indisponivel(MotivoIndisponivel Motivo, string Mensagem);

/// <summary>
/// Agenda de um profissional para conferir horários: grade, bloqueios que o afetam e o que já está ocupado.
/// <paramref name="Ocupados"/> são agendamentos que ocupam a agenda (cancelados fora), já sem o que está sendo remarcado.
/// </summary>
public sealed record AgendaDoProfissional(
    TimeZoneInfo Fuso,
    IReadOnlyCollection<FaixaGrade> Grade,
    IReadOnlyCollection<Intervalo> Bloqueios,
    IReadOnlyCollection<Intervalo> Ocupados);

/// <summary>
/// Calcula horários livres e confere um horário específico. As duas coisas usam a mesma regra:
/// o que aparece como livre é exatamente o que se consegue marcar.
/// </summary>
public static class CalculadoraDisponibilidade
{
    /// <summary>
    /// Confere se dá para marcar um atendimento de <paramref name="duracao"/> (que ocupa a agenda por
    /// <paramref name="tempoNaAgenda"/>, com o intervalo depois) começando em <paramref name="inicio"/>.
    /// Devolve null se dá, ou o motivo se não dá.
    /// </summary>
    public static Indisponivel? Conferir(
        DateTimeOffset inicio, TimeSpan duracao, TimeSpan tempoNaAgenda, AgendaDoProfissional agenda, RegrasDeMarcacao regras)
    {
        var atendimento = new Intervalo(inicio, inicio + duracao);
        var ocupacao = new Intervalo(inicio, inicio + tempoNaAgenda);

        if (inicio < regras.Agora - regras.ToleranciaPassado)
            return new(MotivoIndisponivel.JaPassou, "Este horário já passou.");
        if (regras.AntecedenciaMinima > TimeSpan.Zero && inicio < regras.Agora + regras.AntecedenciaMinima)
            return new(MotivoIndisponivel.Antecedencia, $"Os agendamentos precisam de pelo menos {Texto(regras.AntecedenciaMinima)} de antecedência.");
        if (regras.JanelaMaxima is { } janela && inicio > regras.Agora + janela)
            return new(MotivoIndisponivel.ForaDaJanela, $"Só é possível agendar até {janela.TotalDays:0} dias à frente.");

        // O atendimento precisa caber numa faixa de trabalho; o intervalo depois (limpeza) pode passar do expediente.
        if (regras.ExigirGrade && !FaixasDoDia(DiaLocal(inicio, agenda.Fuso), agenda).Any(atendimento.CabeEm))
            return new(MotivoIndisponivel.ForaDoExpediente, "Fora do horário de trabalho do profissional.");
        if (agenda.Bloqueios.Any(b => b.Conflita(ocupacao)))
            return new(MotivoIndisponivel.Bloqueado, "O profissional está bloqueado neste horário (folga, férias ou feriado).");
        if (agenda.Ocupados.Any(o => o.Conflita(ocupacao)))
            return new(MotivoIndisponivel.Ocupado, "Este horário já está ocupado.");
        return null;
    }

    /// <summary>Inícios livres no dia (horário local da empresa), de 15 em 15 minutos dentro de cada faixa.</summary>
    public static IReadOnlyList<DateTimeOffset> HorariosLivres(
        DateOnly dia, TimeSpan duracao, TimeSpan tempoNaAgenda, AgendaDoProfissional agenda, RegrasDeMarcacao regras)
    {
        var livres = new List<DateTimeOffset>();
        foreach (var faixa in FaixasDoDia(dia, agenda))
            for (var inicio = faixa.Inicio; inicio + duracao <= faixa.Fim; inicio += RegrasDeMarcacao.Passo)
                if (Conferir(inicio, duracao, tempoNaAgenda, agenda, regras) is null)
                    livres.Add(inicio);
        return livres;
    }

    /// <summary>
    /// "Qualquer profissional": entre os candidatos livres no horário, o com menos atendimentos naquele dia
    /// (divide o trabalho); empate fica com a ordem recebida. Se ninguém está livre, devolve o motivo:
    /// ocupado/bloqueado tem prioridade (o horário existia, alguém chegou antes); senão, o do primeiro candidato.
    /// </summary>
    public static (Guid? ProfissionalId, Indisponivel? Motivo) EscolherProfissional(
        DateTimeOffset inicio, TimeSpan duracao, TimeSpan tempoNaAgenda,
        IReadOnlyList<(Guid Id, AgendaDoProfissional Agenda)> candidatos, RegrasDeMarcacao regras)
    {
        var motivos = new List<Indisponivel>();
        var livres = new List<(Guid Id, int NoDia)>();
        foreach (var (id, agenda) in candidatos)
        {
            if (Conferir(inicio, duracao, tempoNaAgenda, agenda, regras) is { } motivo)
            {
                motivos.Add(motivo);
                continue;
            }
            var dia = DiaLocal(inicio, agenda.Fuso);
            livres.Add((id, agenda.Ocupados.Count(o => DiaLocal(o.Inicio, agenda.Fuso) == dia)));
        }

        if (livres.Count > 0) return (livres.MinBy(l => l.NoDia).Id, null);
        var conflito = motivos.FirstOrDefault(m => m.Motivo is MotivoIndisponivel.Ocupado or MotivoIndisponivel.Bloqueado);
        return (null, conflito ?? motivos.FirstOrDefault() ?? new(MotivoIndisponivel.ForaDoExpediente, "Nenhum profissional atende este serviço."));
    }

    /// <summary>Faixas da grade no dia local informado, em UTC.</summary>
    private static IEnumerable<Intervalo> FaixasDoDia(DateOnly dia, AgendaDoProfissional agenda) =>
        agenda.Grade
            .Where(f => f.Dia == dia.DayOfWeek)
            .OrderBy(f => f.Inicio)
            .Select(f => new Intervalo(
                HoraLocal.ParaUtcAjustando(dia.ToDateTime(f.Inicio), agenda.Fuso),
                HoraLocal.ParaUtcAjustando(dia.ToDateTime(f.Fim), agenda.Fuso)));

    private static DateOnly DiaLocal(DateTimeOffset instante, TimeZoneInfo fuso) =>
        DateOnly.FromDateTime(HoraLocal.ParaLocal(instante, fuso));

    private static string Texto(TimeSpan t) =>
        t.TotalHours >= 1 && t.Minutes == 0 ? $"{t.TotalHours:0} hora{(t.TotalHours >= 2 ? "s" : "")}" : $"{t.TotalMinutes:0} minutos";
}
