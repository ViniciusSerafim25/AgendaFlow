using AgendaFlow.Domain.Agenda;
using AgendaFlow.Domain.Comum;
using AgendaFlow.Domain.Servicos;

namespace AgendaFlow.UnitTests;

public sealed class AgendamentoTests
{
    private static readonly Guid Empresa = Guid.NewGuid();
    private static readonly DateTimeOffset Agora = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
    // 14h no horário de Brasília = 17h UTC.
    private static readonly DateTimeOffset Amanha14h = new(2026, 3, 11, 14, 0, 0, TimeSpan.FromHours(-3));

    private static Servico Corte(int duracao = 30, int intervalo = 0)
    {
        var s = new Servico(Empresa, "Corte", duracao, 45m);
        s.Atualizar("Corte", null, duracao, intervalo, 45m);
        return s;
    }

    private static Agendamento Novo(Servico? servico = null, bool confirmado = false) =>
        new(Empresa, Guid.NewGuid(), Guid.NewGuid(), servico ?? Corte(), Amanha14h,
            OrigemAgendamento.Painel, confirmado, observacoes: null, Agora);

    [Fact]
    public void Guarda_em_UTC_e_calcula_o_fim_pela_duracao()
    {
        var a = Novo(Corte(duracao: 45, intervalo: 15));
        Assert.Equal(TimeSpan.Zero, a.Inicio.Offset);
        Assert.Equal(new DateTimeOffset(2026, 3, 11, 17, 0, 0, TimeSpan.Zero), a.Inicio);
        Assert.Equal(a.Inicio.AddMinutes(45), a.Fim);
        Assert.Equal(a.Inicio.AddMinutes(60), a.OcupadoAte); // o intervalo também ocupa a agenda
    }

    [Fact]
    public void Copia_o_preco_do_servico_na_hora_de_agendar()
    {
        var servico = Corte();
        var a = Novo(servico);
        servico.Atualizar("Corte", null, 30, 0, 60m); // reajuste depois
        Assert.Equal(45m, a.Preco);
    }

    [Fact]
    public void Comeca_pendente_ou_confirmado_conforme_a_empresa()
    {
        Assert.Equal(StatusAgendamento.Pendente, Novo().Status);
        Assert.Equal(StatusAgendamento.Confirmado, Novo(confirmado: true).Status);
    }

    [Fact]
    public void Fluxo_completo_pendente_confirmado_concluido()
    {
        var a = Novo();
        a.Confirmar();
        a.Concluir(Amanha14h.AddMinutes(30));
        Assert.Equal(StatusAgendamento.Concluido, a.Status);
        Assert.True(a.OcupaAgenda);
    }

    [Fact]
    public void Cancelado_libera_o_horario_e_guarda_o_motivo()
    {
        var a = Novo(confirmado: true);
        a.Cancelar("Cliente pediu", Agora);
        Assert.Equal(StatusAgendamento.Cancelado, a.Status);
        Assert.False(a.OcupaAgenda);
        Assert.Equal("Cliente pediu", a.MotivoCancelamento);
        Assert.Equal(Agora, a.CanceladoEm);
    }

    [Fact]
    public void Nao_confirma_o_que_ja_foi_cancelado()
    {
        var a = Novo();
        a.Cancelar(null, Agora);
        Assert.Throws<RegraDeNegocioException>(a.Confirmar);
    }

    [Fact]
    public void Nao_cancela_atendimento_concluido()
    {
        var a = Novo(confirmado: true);
        a.Concluir(Amanha14h);
        Assert.Throws<RegraDeNegocioException>(() => a.Cancelar(null, Agora));
    }

    [Fact]
    public void Nao_conclui_nem_marca_falta_antes_do_horario()
    {
        var a = Novo(confirmado: true);
        Assert.Throws<RegraDeNegocioException>(() => a.Concluir(Agora));
        Assert.Throws<RegraDeNegocioException>(() => a.MarcarFalta(Agora));
        a.MarcarFalta(Amanha14h.AddMinutes(10));
        Assert.Equal(StatusAgendamento.NaoCompareceu, a.Status);
    }

    [Fact]
    public void Nao_agenda_servico_inativo_nem_de_outra_empresa()
    {
        var inativo = Corte();
        inativo.Desativar();
        Assert.Throws<RegraDeNegocioException>(() => Novo(inativo));

        var deOutra = new Servico(Guid.NewGuid(), "Corte", 30, 45m);
        Assert.Throws<RegraDeNegocioException>(() => Novo(deOutra));
    }

    // ---------------- Cancelamento pelo cliente (link da página pública) ----------------

    [Fact]
    public void Cliente_cancela_ate_a_antecedencia_minima()
    {
        var umaHora = TimeSpan.FromHours(1);
        var a = Novo();
        Assert.True(a.PodeSerCanceladoPeloCliente(umaHora, a.Inicio.AddHours(-1)));
        Assert.False(a.PodeSerCanceladoPeloCliente(umaHora, a.Inicio.AddMinutes(-59)));

        var tarde = Assert.Throws<RegraDeNegocioException>(() => a.CancelarPeloCliente(umaHora, a.Inicio.AddMinutes(-30)));
        Assert.Contains("prazo", tarde.Message);

        a.CancelarPeloCliente(umaHora, a.Inicio.AddHours(-2));
        Assert.Equal(StatusAgendamento.Cancelado, a.Status);
        Assert.Equal("Cancelado pelo cliente.", a.MotivoCancelamento);
        Assert.False(a.PodeSerCanceladoPeloCliente(umaHora, a.Inicio.AddHours(-2))); // já cancelado
        Assert.Throws<RegraDeNegocioException>(() => a.CancelarPeloCliente(umaHora, a.Inicio.AddHours(-2)));
    }

    [Fact]
    public void Codigo_do_cliente_guarda_so_um_hash_sha256()
    {
        var a = Novo();
        Assert.Null(a.CodigoClienteHash);
        Assert.Throws<ArgumentException>(() => a.DefinirCodigoDoCliente(new byte[10]));
        a.DefinirCodigoDoCliente(new byte[32]);
        Assert.Equal(32, a.CodigoClienteHash!.Length);
    }
}
