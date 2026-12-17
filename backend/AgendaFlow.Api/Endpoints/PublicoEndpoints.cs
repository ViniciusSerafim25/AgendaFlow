using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Publico;

namespace AgendaFlow.Api.Endpoints;

/// <summary>
/// Página pública de agendamento: sem login, a empresa vem do endereço. Marcar e cancelar têm limite por IP.
/// Nada aqui devolve dados de clientes.
/// </summary>
public static class PublicoEndpoints
{
    public const string PoliticaConsulta = "publico-consulta";
    public const string PoliticaAlteracao = "publico-alteracao";

    public static void MapPublico(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/publico/{slug}")
            .AllowAnonymous()
            .AddEndpointFilter<FiltroEmpresaPublica>()
            .RequireRateLimiting(PoliticaConsulta)
            .WithTags("Página pública");

        // Buscada pelo servidor do Next (um IP só para todos os visitantes): sem limite por IP.
        g.MapGet("/", (ServicoPaginaPublica s, CancellationToken ct) => s.ObterAsync(ct))
            .DisableRateLimiting()
            .WithSummary("Empresa, serviços e profissionais que dá para agendar, e a janela de dias.");
        g.MapGet("/dias", (Guid servicoId, DateOnly de, DateOnly ate, Guid? profissionalId, ServicoPaginaPublica s, CancellationToken ct) =>
                s.DiasAsync(servicoId, de, ate, profissionalId, ct))
            .WithSummary("Dias do período com algum horário livre (sem profissional = qualquer um).");
        g.MapGet("/horarios", (Guid servicoId, DateOnly data, Guid? profissionalId, ServicoPaginaPublica s, CancellationToken ct) =>
                s.HorariosAsync(servicoId, data, profissionalId, ct))
            .WithSummary("Horários livres do dia (sem profissional = de qualquer um).");
        g.MapPost("/agendamentos", async (PedidoPublico pedido, ServicoPaginaPublica s, CancellationToken ct) =>
                TypedResults.Created((string?)null, await s.MarcarAsync(pedido, ct)))
            .Validar<PedidoPublico>()
            .RequireRateLimiting(PoliticaAlteracao)
            .WithSummary("Marca. Devolve o código do link do cliente (só desta vez). Ocupado → 409; fora das regras → 422.");
        g.MapGet("/agendamentos/{codigo}", (string codigo, ServicoPaginaPublica s, CancellationToken ct) => s.ObterPorCodigoAsync(codigo, ct))
            .WithSummary("O agendamento pelo código do link.");
        g.MapPost("/agendamentos/{codigo}/cancelar", (string codigo, ServicoPaginaPublica s, CancellationToken ct) => s.CancelarPorCodigoAsync(codigo, ct))
            .RequireRateLimiting(PoliticaAlteracao)
            .WithSummary("O cliente cancela, até a antecedência mínima da empresa.");
    }
}
