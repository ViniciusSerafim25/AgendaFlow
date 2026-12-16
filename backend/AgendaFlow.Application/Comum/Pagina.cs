namespace AgendaFlow.Application.Comum;

/// <summary>Uma página de resultados e o total, para o frontend montar a paginação.</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total, int Numero, int Tamanho)
{
    public const int TamanhoPadrao = 20;
    public const int TamanhoMaximo = 100;

    /// <summary>Corrige número e tamanho fora da faixa em vez de recusar o pedido.</summary>
    public static (int Numero, int Tamanho) Normalizar(int? numero, int? tamanho) =>
        (Math.Max(numero ?? 1, 1), Math.Clamp(tamanho ?? TamanhoPadrao, 1, TamanhoMaximo));
}
