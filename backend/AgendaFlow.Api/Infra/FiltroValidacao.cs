using FluentValidation;

namespace AgendaFlow.Api.Infra;

/// <summary>
/// Valida o corpo do pedido com o validador FluentValidation do tipo antes do endpoint rodar.
/// Inválido → 400 ValidationProblem com os erros por campo (nomes em camelCase, como no JSON).
/// </summary>
internal sealed class FiltroValidacao<T>(IValidator<T> validador) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var pedido = ctx.Arguments.OfType<T>().FirstOrDefault();
        if (pedido is null)
            return Results.Problem("Corpo do pedido ausente.", statusCode: StatusCodes.Status400BadRequest);

        var resultado = await validador.ValidateAsync(pedido, ctx.HttpContext.RequestAborted);
        if (resultado.IsValid)
            return await next(ctx);

        return Results.ValidationProblem(resultado.Errors
            .GroupBy(e => CamelCase(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));
    }

    private static string CamelCase(string nome) =>
        string.IsNullOrEmpty(nome) ? nome : char.ToLowerInvariant(nome[0]) + nome[1..];
}

internal static class ValidacaoExtensions
{
    /// <summary>Valida o corpo do tipo <typeparamref name="T"/> com FluentValidation.</summary>
    public static RouteHandlerBuilder Validar<T>(this RouteHandlerBuilder rota) =>
        rota.AddEndpointFilter<FiltroValidacao<T>>().ProducesValidationProblem();
}
