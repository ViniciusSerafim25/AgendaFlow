using AgendaFlow.Application.Dashboard;
using AgendaFlow.Domain.Agenda;

namespace AgendaFlow.UnitTests;

public sealed class DashboardTests
{
    private static Grupo G(StatusAgendamento s, int qtd, decimal soma, OrigemAgendamento o = OrigemAgendamento.Painel) => new(s, o, qtd, soma);

    [Fact]
    public void Soma_separa_realizado_de_em_aberto_e_conta_as_origens()
    {
        var n = Indicadores.Somar(
        [
            G(StatusAgendamento.Concluido, 3, 150m),
            G(StatusAgendamento.Concluido, 1, 40m, OrigemAgendamento.PaginaPublica),
            G(StatusAgendamento.Confirmado, 2, 100m),
            G(StatusAgendamento.Pendente, 1, 30m, OrigemAgendamento.PaginaPublica),
            G(StatusAgendamento.Cancelado, 2, 90m),
            G(StatusAgendamento.NaoCompareceu, 1, 50m),
        ]);

        Assert.Equal(10, n.Total);
        Assert.Equal(4, n.Concluidos);
        Assert.Equal(1, n.Faltas);
        Assert.Equal(2, n.Cancelados);
        Assert.Equal(3, n.EmAberto);
        Assert.Equal(190m, n.FaturamentoRealizado); // cancelados e faltas não entram
        Assert.Equal(130m, n.FaturamentoEmAberto);
        Assert.Equal(2, n.DaPaginaPublica);
        Assert.Equal(8, n.DoPainel);
    }

    [Fact]
    public void Mes_vazio_da_zero_em_tudo()
    {
        var n = Indicadores.Somar([]);
        Assert.Equal(new NumerosDoPeriodo(0, 0, 0, 0, 0, 0m, 0m, 0, 0), n);
    }
}
