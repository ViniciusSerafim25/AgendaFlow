namespace AgendaFlow.Domain.Comum;

/// <summary>
/// Uma regra do negócio foi violada (ex.: confirmar um agendamento cancelado).
/// A API transforma em resposta 422 com a mensagem; não é erro do servidor.
/// </summary>
public sealed class RegraDeNegocioException(string mensagem) : Exception(mensagem);
