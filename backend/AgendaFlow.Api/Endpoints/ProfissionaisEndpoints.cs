using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Profissionais;

namespace AgendaFlow.Api.Endpoints;

/// <summary>Profissionais, os serviços que fazem e a grade semanal. Todos consultam; só o dono altera.</summary>
public static class ProfissionaisEndpoints
{
    public static void MapProfissionais(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/profissionais").WithTags("Profissionais");

        g.MapGet("/", (bool? ativos, ServicoProfissionais s, CancellationToken ct) => s.ListarAsync(ativos, ct))
            .WithSummary("Lista em ordem alfabética, com os ids dos serviços de cada um.");
        g.MapGet("/{id:guid}", (Guid id, ServicoProfissionais s, CancellationToken ct) => s.ObterAsync(id, ct))
            .WithName("ObterProfissional")
            .WithSummary("Dados, serviços e grade semanal.");

        var dono = g.MapGroup("").RequireAuthorization(Politicas.Dono);
        dono.MapPost("/", async (ProfissionalRequest pedido, ServicoProfissionais s, CancellationToken ct) =>
            {
                var profissional = await s.CriarAsync(pedido, ct);
                return TypedResults.CreatedAtRoute(profissional, "ObterProfissional", new { id = profissional.Id });
            })
            .Validar<ProfissionalRequest>();
        dono.MapPut("/{id:guid}", (Guid id, ProfissionalRequest pedido, ServicoProfissionais s, CancellationToken ct) =>
                s.AtualizarAsync(id, pedido, ct))
            .Validar<ProfissionalRequest>();
        dono.MapPut("/{id:guid}/servicos", (Guid id, ServicosDoProfissionalRequest pedido, ServicoProfissionais s, CancellationToken ct) =>
                s.DefinirServicosAsync(id, pedido, ct))
            .Validar<ServicosDoProfissionalRequest>()
            .WithSummary("Troca a lista de serviços que o profissional faz.");
        dono.MapPut("/{id:guid}/horarios", (Guid id, HorariosDoProfissionalRequest pedido, ServicoProfissionais s, CancellationToken ct) =>
                s.DefinirHorariosAsync(id, pedido, ct))
            .Validar<HorariosDoProfissionalRequest>()
            .WithSummary("Troca a grade semanal. Almoço = vão entre duas faixas do mesmo dia (ex.: 08:00–12:00 e 13:00–18:00).");
        dono.MapPost("/{id:guid}/ativar", async (Guid id, ServicoProfissionais s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, true, ct);
            return TypedResults.NoContent();
        });
        dono.MapPost("/{id:guid}/desativar", async (Guid id, ServicoProfissionais s, CancellationToken ct) =>
            {
                await s.DefinirAtivoAsync(id, false, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Não recebe novos agendamentos; o histórico continua.");
    }
}
