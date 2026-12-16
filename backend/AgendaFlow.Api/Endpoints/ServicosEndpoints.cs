using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Servicos;

namespace AgendaFlow.Api.Endpoints;

/// <summary>Catálogo de serviços. Todos consultam; só o dono altera.</summary>
public static class ServicosEndpoints
{
    public static void MapServicos(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/servicos").WithTags("Serviços");

        g.MapGet("/", (bool? ativos, ServicoServicos s, CancellationToken ct) => s.ListarAsync(ativos, ct))
            .WithSummary("Lista em ordem alfabética; ?ativos=true para só os ativos.");
        g.MapGet("/{id:guid}", (Guid id, ServicoServicos s, CancellationToken ct) => s.ObterAsync(id, ct))
            .WithName("ObterServico");

        var dono = g.MapGroup("").RequireAuthorization(Politicas.Dono);
        dono.MapPost("/", async (ServicoRequest pedido, ServicoServicos s, CancellationToken ct) =>
            {
                var servico = await s.CriarAsync(pedido, ct);
                return TypedResults.CreatedAtRoute(servico, "ObterServico", new { id = servico.Id });
            })
            .Validar<ServicoRequest>();
        dono.MapPut("/{id:guid}", (Guid id, ServicoRequest pedido, ServicoServicos s, CancellationToken ct) =>
                s.AtualizarAsync(id, pedido, ct))
            .Validar<ServicoRequest>()
            .WithSummary("Altera. Agendamentos já marcados mantêm o preço e a duração da época.");
        dono.MapPost("/{id:guid}/ativar", async (Guid id, ServicoServicos s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, true, ct);
            return TypedResults.NoContent();
        });
        dono.MapPost("/{id:guid}/desativar", async (Guid id, ServicoServicos s, CancellationToken ct) =>
            {
                await s.DefinirAtivoAsync(id, false, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Some da página pública e de novos agendamentos; o histórico continua.");
    }
}
