using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;

namespace AgendaFlow.UnitTests;

public sealed class DisponibilidadeTests
{
    private static readonly TimeZoneInfo SaoPaulo = HoraLocal.Fuso("America/Sao_Paulo");
    // Segunda-feira, 21/12/2026.
    private static readonly DateOnly Segunda = new(2026, 12, 21);
    private static readonly TimeSpan MeiaHora = TimeSpan.FromMinutes(30);

    /// <summary>Segunda 09–12 e 13–18 (almoço 12–13).</summary>
    private static readonly FaixaGrade[] GradeComAlmoco =
    [
        new(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0)),
        new(DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(18, 0)),
    ];

    private static DateTimeOffset Local(int hora, int minuto = 0, DateOnly? dia = null) =>
        HoraLocal.ParaUtc((dia ?? Segunda).ToDateTime(new TimeOnly(hora, minuto)), SaoPaulo);

    private static AgendaDoProfissional Agenda(IEnumerable<Intervalo>? bloqueios = null, IEnumerable<Intervalo>? ocupados = null, FaixaGrade[]? grade = null) =>
        new(SaoPaulo, grade ?? GradeComAlmoco, [.. bloqueios ?? []], [.. ocupados ?? []]);

    /// <summary>"Agora" bem antes do dia testado, com regras do painel.</summary>
    private static readonly RegrasDeMarcacao Painel = RegrasDeMarcacao.Painel(Local(8, 0, Segunda.AddDays(-7)));

    private static string[] Horas(IEnumerable<DateTimeOffset> livres) =>
        [.. livres.Select(i => HoraLocal.ParaLocal(i, SaoPaulo).ToString("HH:mm"))];

    [Fact]
    public void Horarios_de_15_em_15_dentro_das_faixas_respeitando_o_almoco()
    {
        var livres = Horas(CalculadoraDisponibilidade.HorariosLivres(Segunda, TimeSpan.FromHours(1), TimeSpan.FromHours(1), Agenda(), Painel));
        Assert.Equal("09:00", livres[0]);
        Assert.Equal("11:00", livres[Array.IndexOf(livres, "11:00")]);
        Assert.DoesNotContain("11:15", livres); // terminaria 12:15, no almoço
        Assert.Contains("13:00", livres);
        Assert.Equal("17:00", livres[^1]);      // último que termina até 18:00
        Assert.Equal(9 + 17, livres.Length);   // 09:00–11:00 (9) + 13:00–17:00 (17)
    }

    [Fact]
    public void Dia_sem_grade_nao_tem_horarios()
    {
        var terca = Segunda.AddDays(1);
        Assert.Empty(CalculadoraDisponibilidade.HorariosLivres(terca, MeiaHora, MeiaHora, Agenda(), Painel));
    }

    [Fact]
    public void Intervalo_depois_do_servico_bate_no_proximo_agendamento()
    {
        // Ocupado das 10:00 às 11:00. Serviço de 30 min + 15 de limpeza.
        var agenda = Agenda(ocupados: [new Intervalo(Local(10), Local(11))]);
        var livres = Horas(CalculadoraDisponibilidade.HorariosLivres(Segunda, MeiaHora, TimeSpan.FromMinutes(45), agenda, Painel));

        Assert.Contains("09:15", livres);          // 09:15–09:45, limpeza até 10:00: encosta, não conflita
        Assert.DoesNotContain("09:30", livres);    // limpeza até 10:15: conflita
        Assert.DoesNotContain("10:30", livres);
        Assert.Contains("11:00", livres);          // intervalo semiaberto: começa quando o outro acaba
    }

    [Fact]
    public void Intervalo_depois_pode_passar_do_fim_do_expediente()
    {
        var livres = Horas(CalculadoraDisponibilidade.HorariosLivres(Segunda, MeiaHora, TimeSpan.FromMinutes(60), Agenda(), Painel));
        Assert.Equal("17:30", livres[^1]); // atende até 18:00; a limpeza vai até 18:30
    }

    [Fact]
    public void Bloqueio_tira_os_horarios_que_tocam_nele()
    {
        var agenda = Agenda(bloqueios: [new Intervalo(Local(14), Local(16))]);
        var livres = Horas(CalculadoraDisponibilidade.HorariosLivres(Segunda, MeiaHora, MeiaHora, agenda, Painel));
        Assert.Contains("13:30", livres);
        Assert.DoesNotContain("13:45", livres);
        Assert.DoesNotContain("15:45", livres);
        Assert.Contains("16:00", livres);
    }

    [Fact]
    public void Conferir_explica_o_motivo()
    {
        var agenda = Agenda(bloqueios: [new Intervalo(Local(15), Local(16))], ocupados: [new Intervalo(Local(10), Local(11))]);
        string? Motivo(DateTimeOffset inicio) => CalculadoraDisponibilidade.Conferir(inicio, MeiaHora, MeiaHora, agenda, Painel)?.Mensagem;

        Assert.Null(Motivo(Local(9)));
        Assert.Equal(MotivoIndisponivel.Ocupado, CalculadoraDisponibilidade.Conferir(Local(10, 30), MeiaHora, MeiaHora, agenda, Painel)?.Motivo);
        Assert.Contains("ocupado", Motivo(Local(10, 30)));
        Assert.Contains("bloqueado", Motivo(Local(15)));
        Assert.Contains("Fora do horário", Motivo(Local(12, 15)));
        Assert.Contains("Fora do horário", Motivo(Local(8, 45)));   // começa antes da faixa
        Assert.Contains("Fora do horário", Motivo(Local(17, 45)));  // termina depois da faixa
    }

    [Fact]
    public void Encaixe_ignora_a_grade_mas_nunca_agendamento_nem_bloqueio()
    {
        var agenda = Agenda(bloqueios: [new Intervalo(Local(19), Local(20))], ocupados: [new Intervalo(Local(12), Local(13))]);
        var encaixe = Painel with { ExigirGrade = false };
        Assert.Null(CalculadoraDisponibilidade.Conferir(Local(18, 30), MeiaHora, MeiaHora, agenda, encaixe));
        Assert.NotNull(CalculadoraDisponibilidade.Conferir(Local(12, 15), MeiaHora, MeiaHora, agenda, encaixe));
        Assert.NotNull(CalculadoraDisponibilidade.Conferir(Local(19), MeiaHora, MeiaHora, agenda, encaixe));
    }

    [Fact]
    public void Painel_aceita_ate_30_minutos_no_passado()
    {
        var agora = RegrasDeMarcacao.Painel(Local(10, 10));
        Assert.Null(CalculadoraDisponibilidade.Conferir(Local(9, 45), MeiaHora, MeiaHora, Agenda(), agora));
        Assert.Equal(MotivoIndisponivel.JaPassou, CalculadoraDisponibilidade.Conferir(Local(9, 30), MeiaHora, MeiaHora, Agenda(), agora)?.Motivo);

        var livres = Horas(CalculadoraDisponibilidade.HorariosLivres(Segunda, MeiaHora, MeiaHora, Agenda(), agora));
        Assert.Equal("09:45", livres[0]);
    }

    [Fact]
    public void Pagina_publica_exige_antecedencia_e_respeita_a_janela()
    {
        var regras = RegrasDeMarcacao.PaginaPublica(Local(10), antecedenciaMinimaMinutos: 120, janelaMaximaDias: 7);
        Assert.Contains("2 horas de antecedência", CalculadoraDisponibilidade.Conferir(Local(11, 45), MeiaHora, MeiaHora, Agenda(), regras)?.Mensagem);
        Assert.Null(CalculadoraDisponibilidade.Conferir(Local(13), MeiaHora, MeiaHora, Agenda(), regras));

        var duasSemanas = Segunda.AddDays(14);
        Assert.Equal(MotivoIndisponivel.ForaDaJanela, CalculadoraDisponibilidade.Conferir(Local(9, 0, duasSemanas), MeiaHora, MeiaHora, Agenda(), regras)?.Motivo);
        Assert.Empty(CalculadoraDisponibilidade.HorariosLivres(duasSemanas, MeiaHora, MeiaHora, Agenda(), regras));
    }

    // ---------------- Fuso e horário de verão ----------------

    [Fact]
    public void Horario_local_vira_utc_pelo_fuso_da_empresa()
    {
        var manaus = HoraLocal.Fuso("America/Manaus"); // UTC-4
        var instante = HoraLocal.ParaUtc(new DateTime(2026, 12, 21, 9, 0, 0), manaus);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 13, 0, 0, TimeSpan.Zero), instante);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 0, 0), HoraLocal.ParaLocal(instante, manaus));
    }

    [Fact]
    public void Hora_pulada_no_horario_de_verao_e_recusada_e_a_repetida_fica_com_a_primeira()
    {
        var novaYork = HoraLocal.Fuso("America/New_York");
        // 08/03/2026: 02:00 vira 03:00 (02:30 não existe).
        Assert.Throws<RegraDeNegocioException>(() => HoraLocal.ParaUtc(new DateTime(2026, 3, 8, 2, 30, 0), novaYork));
        // 01/11/2026: 01:30 acontece duas vezes; fica a primeira (ainda no horário de verão, UTC-4).
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero), HoraLocal.ParaUtc(new DateTime(2026, 11, 1, 1, 30, 0), novaYork));
    }

    [Fact]
    public void Grade_no_dia_da_mudanca_de_horario_nao_inventa_nem_perde_horarios()
    {
        var novaYork = HoraLocal.Fuso("America/New_York");
        var domingoDaMudanca = new DateOnly(2026, 3, 8);
        var agenda = new AgendaDoProfissional(novaYork, [new(DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(4, 0))], [], []);
        var livres = CalculadoraDisponibilidade.HorariosLivres(domingoDaMudanca, TimeSpan.FromHours(1), TimeSpan.FromHours(1), agenda,
            RegrasDeMarcacao.Painel(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));
        var locais = livres.Select(i => HoraLocal.ParaLocal(i, novaYork).ToString("HH:mm")).ToArray();

        // A faixa 01:00–04:00 tem só 2 horas reais nesse dia: 01:00 (até 03:00 local) … 03:00 (até 04:00).
        Assert.DoesNotContain(locais, h => h.StartsWith("02"));
        Assert.Equal("01:00", locais[0]);
        Assert.Equal("03:00", locais[^1]);
        Assert.All(livres, i => Assert.Equal(0, i.Offset.Ticks)); // tudo em UTC
    }

    // ---------------- "Qualquer profissional" (página pública) ----------------

    private static readonly Guid Ana = Guid.NewGuid(), Joao = Guid.NewGuid();

    [Fact]
    public void Qualquer_profissional_escolhe_o_livre_com_menos_atendimentos_no_dia()
    {
        var agendaAna = Agenda(ocupados: [new(Local(9), Local(9, 30)), new(Local(14), Local(14, 30))]);
        var agendaJoao = Agenda(ocupados: [new(Local(15), Local(15, 30))]);
        var (escolhido, motivo) = CalculadoraDisponibilidade.EscolherProfissional(
            Local(10), MeiaHora, MeiaHora, [(Ana, agendaAna), (Joao, agendaJoao)], Painel);
        Assert.Equal(Joao, escolhido);
        Assert.Null(motivo);

        // João ocupado às 15h: sobra a Ana, mesmo mais cheia.
        (escolhido, _) = CalculadoraDisponibilidade.EscolherProfissional(
            Local(15), MeiaHora, MeiaHora, [(Ana, agendaAna), (Joao, agendaJoao)], Painel);
        Assert.Equal(Ana, escolhido);
    }

    [Fact]
    public void Qualquer_profissional_sem_ninguem_livre_prefere_o_motivo_de_conflito()
    {
        var foraDaGrade = Agenda(grade: []);
        var ocupado = Agenda(ocupados: [new(Local(10), Local(11))]);
        var (escolhido, motivo) = CalculadoraDisponibilidade.EscolherProfissional(
            Local(10), MeiaHora, MeiaHora, [(Ana, foraDaGrade), (Joao, ocupado)], Painel);
        Assert.Null(escolhido);
        Assert.Equal(MotivoIndisponivel.Ocupado, motivo!.Motivo); // 409: o horário existia e foi tomado

        (_, motivo) = CalculadoraDisponibilidade.EscolherProfissional(Local(10), MeiaHora, MeiaHora, [(Ana, foraDaGrade)], Painel);
        Assert.Equal(MotivoIndisponivel.ForaDoExpediente, motivo!.Motivo);
    }
}
