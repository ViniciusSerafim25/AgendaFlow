using AgendaFlow.Domain.Agenda;

namespace AgendaFlow.Application.Dashboard;

/// <summary>Uma linha do agrupamento feito no banco: quantos agendamentos e quanto somam, por estado e origem.</summary>
public readonly record struct Grupo(StatusAgendamento Status, OrigemAgendamento Origem, int Quantidade, decimal Soma);

/// <summary>Soma os grupos nos números do painel. Função pura: a regra de "o que conta como quê" fica só aqui.</summary>
public static class Indicadores
{
    public static bool EmAberto(StatusAgendamento s) => s is StatusAgendamento.Pendente or StatusAgendamento.Confirmado;

    public static NumerosDoPeriodo Somar(IEnumerable<Grupo> grupos)
    {
        var lista = grupos as IReadOnlyCollection<Grupo> ?? [.. grupos];
        int Qtd(Func<Grupo, bool> f) => lista.Where(f).Sum(g => g.Quantidade);
        decimal Soma(Func<Grupo, bool> f) => lista.Where(f).Sum(g => g.Soma);

        return new NumerosDoPeriodo(
            Total: Qtd(_ => true),
            Concluidos: Qtd(g => g.Status == StatusAgendamento.Concluido),
            Faltas: Qtd(g => g.Status == StatusAgendamento.NaoCompareceu),
            Cancelados: Qtd(g => g.Status == StatusAgendamento.Cancelado),
            EmAberto: Qtd(g => EmAberto(g.Status)),
            FaturamentoRealizado: Soma(g => g.Status == StatusAgendamento.Concluido),
            FaturamentoEmAberto: Soma(g => EmAberto(g.Status)),
            DaPaginaPublica: Qtd(g => g.Origem == OrigemAgendamento.PaginaPublica),
            DoPainel: Qtd(g => g.Origem == OrigemAgendamento.Painel));
    }
}
