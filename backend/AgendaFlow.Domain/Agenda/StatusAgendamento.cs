namespace AgendaFlow.Domain.Agenda;

/// <summary>
/// Pendente → Confirmado → Concluído (ou Não compareceu).
/// Pendente ou Confirmado → Cancelado. Os valores são gravados no banco: não renumere.
/// </summary>
public enum StatusAgendamento
{
    Pendente = 0,
    Confirmado = 1,
    Concluido = 2,
    Cancelado = 3,
    NaoCompareceu = 4,
}

/// <summary>De onde veio o agendamento.</summary>
public enum OrigemAgendamento
{
    Painel = 0,
    PaginaPublica = 1,
}
