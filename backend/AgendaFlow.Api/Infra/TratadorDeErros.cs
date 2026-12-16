using AgendaFlow.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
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
        var (status, titulo, detalhe) = erro switch
        {
            RegraDeNegocioException e => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio", e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflito",
                "Outra pessoa alterou este registro ao mesmo tempo. Recarregue e tente de novo."),
            _ => (0, "", ""),
        };
        if (status == 0) return false; // segue para o tratamento padrão (500)

        http.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = erro,
            ProblemDetails = { Status = status, Title = titulo, Detail = detalhe },
        });
    }
}
