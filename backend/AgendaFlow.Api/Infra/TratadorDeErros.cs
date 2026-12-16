using AgendaFlow.Application.Comum;
using AgendaFlow.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgendaFlow.Api.Infra;

/// <summary>
/// Erros conhecidos viram respostas ProblemDetails claras; o resto vira 500 sem detalhes internos
/// (o erro completo fica só no log).
/// </summary>
internal sealed class TratadorDeErros(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        ProblemDetails? problema = erro switch
        {
            ValidacaoException e => new ValidationProblemDetails(e.Erros.ToDictionary(x => x.Key, x => x.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Dados inválidos",
            },
            NaoAutorizadoException e => Problema(StatusCodes.Status401Unauthorized, "Não autorizado", e.Message),
            ConflitoException e => ComExtras(Problema(StatusCodes.Status409Conflict, "Conflito", e.Message), e.Extras),
            ContaTravadaException e => Problema(StatusCodes.Status423Locked, "Conta travada", e.Message),
            RegraDeNegocioException e => Problema(StatusCodes.Status422UnprocessableEntity, "Regra de negócio", e.Message),
            DbUpdateConcurrencyException => Problema(StatusCodes.Status409Conflict, "Conflito",
                "Outra pessoa alterou este registro ao mesmo tempo. Recarregue e tente de novo."),
            _ => null,
        };
        if (problema is null) return false; // segue para o tratamento padrão (500)

        http.Response.StatusCode = problema.Status!.Value;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = erro,
            ProblemDetails = problema,
        });
    }

    private static ProblemDetails Problema(int status, string titulo, string detalhe) =>
        new() { Status = status, Title = titulo, Detail = detalhe };

    private static ProblemDetails ComExtras(ProblemDetails p, IReadOnlyDictionary<string, object?> extras)
    {
        foreach (var (chave, valor) in extras) p.Extensions[chave] = valor;
        return p;
    }
}
