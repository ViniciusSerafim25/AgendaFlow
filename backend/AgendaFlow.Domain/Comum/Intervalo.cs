namespace AgendaFlow.Domain.Comum;

/// <summary>
/// Período de tempo semiaberto [Inicio, Fim): um atendimento das 9h às 10h não conflita com outro
/// que começa às 10h. Base das regras de conflito e disponibilidade.
/// </summary>
public readonly record struct Intervalo
{
    public DateTimeOffset Inicio { get; }
    public DateTimeOffset Fim { get; }

    public Intervalo(DateTimeOffset inicio, DateTimeOffset fim)
    {
        if (fim <= inicio)
            throw new RegraDeNegocioException("O fim precisa ser depois do início.");
        Inicio = inicio;
        Fim = fim;
    }

    public TimeSpan Duracao => Fim - Inicio;

    /// <summary>Os dois períodos têm algum instante em comum?</summary>
    public bool Conflita(Intervalo outro) => Inicio < outro.Fim && outro.Inicio < Fim;

    /// <summary>Este período cabe inteiro dentro de <paramref name="outro"/>?</summary>
    public bool CabeEm(Intervalo outro) => outro.Inicio <= Inicio && Fim <= outro.Fim;
}
