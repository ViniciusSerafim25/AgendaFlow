using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Agenda;

namespace AgendaFlow.Api.Endpoints;

/// <summary>
/// Agenda do painel. Horários no fuso da empresa, sem deslocamento ("2026-12-21T14:30"); datas "2026-12-21".
/// Dono e recepção marcam, remarcam e bloqueiam.
/// </summary>
public static class AgendaEndpoints
{
    public static void MapAgenda(this RouteGroupBuilder api)
    {
        api.MapGet("/disponibilidade", (Guid servicoId, DateOnly data, Guid? profissionalId, ServicoDisponibilidade s, CancellationToken ct) =>
                s.ConsultarAsync(servicoId, data, profissionalId, ct))
            .WithTags("Agenda")
            .WithSummary("Horários livres do serviço no dia, de 15 em 15 min, por profissional (só quem faz o serviço e está ativo).");

        var g = api.MapGroup("/agendamentos").WithTags("Agenda");

        g.MapGet("/", (DateOnly de, DateOnly ate, Guid? profissionalId, ServicoAgenda s, CancellationToken ct) =>
                s.ListarAsync(de, ate, profissionalId, ct))
            .WithSummary("Agendamentos do período (até 62 dias), com nomes de cliente, profissional e serviço. Inclui cancelados.");
        g.MapGet("/pendentes", (int? limite, ServicoAgenda s, CancellationToken ct) => s.PendentesAsync(limite ?? 10, ct))
            .WithSummary("Pedidos esperando confirmação, do mais antigo para o mais novo (até 50), e quantos são no total.");
        g.MapGet("/{id:guid}", (Guid id, ServicoAgenda s, CancellationToken ct) => s.ObterAsync(id, ct))
            .WithName("ObterAgendamento");
        g.MapPost("/", async (MarcarRequest pedido, ServicoAgenda s, CancellationToken ct) =>
            {
                var agendamento = await s.MarcarAsync(pedido, ct);
                return TypedResults.CreatedAtRoute(agendamento, "ObterAgendamento", new { id = agendamento.Id });
            })
            .Validar<MarcarRequest>()
            .WithSummary("Marca (já confirmado). Horário ocupado ou bloqueado → 409; fora do expediente → 422 (ou use encaixe: true).");
        g.MapPut("/{id:guid}/horario", (Guid id, RemarcarRequest pedido, ServicoAgenda s, CancellationToken ct) => s.RemarcarAsync(id, pedido, ct))
            .Validar<RemarcarRequest>()
            .WithSummary("Remarca: novo horário e/ou outro profissional. Mantém duração e preço.");
        g.MapPost("/{id:guid}/confirmar", (Guid id, MudarEstadoRequest p, ServicoAgenda s, CancellationToken ct) => s.ConfirmarAsync(id, p, ct))
            .Validar<MudarEstadoRequest>();
        g.MapPost("/{id:guid}/concluir", (Guid id, MudarEstadoRequest p, ServicoAgenda s, CancellationToken ct) => s.ConcluirAsync(id, p, ct))
            .Validar<MudarEstadoRequest>();
        g.MapPost("/{id:guid}/falta", (Guid id, MudarEstadoRequest p, ServicoAgenda s, CancellationToken ct) => s.MarcarFaltaAsync(id, p, ct))
            .Validar<MudarEstadoRequest>()
            .WithSummary("O cliente não compareceu.");
        g.MapPost("/{id:guid}/cancelar", (Guid id, CancelarRequest p, ServicoAgenda s, CancellationToken ct) => s.CancelarAsync(id, p, ct))
            .Validar<CancelarRequest>()
            .WithSummary("Cancela e libera o horário.");

        var b = api.MapGroup("/bloqueios").WithTags("Agenda");
        b.MapGet("/", (DateOnly de, DateOnly ate, Guid? profissionalId, ServicoBloqueios s, CancellationToken ct) =>
                s.ListarAsync(de, ate, profissionalId, ct))
            .WithSummary("Bloqueios que tocam o período. Filtrando por profissional, os da empresa toda também vêm.");
        b.MapPost("/", async (BloqueioRequest pedido, ServicoBloqueios s, CancellationToken ct) =>
                TypedResults.Created("/api/bloqueios", await s.CriarAsync(pedido, ct)))
            .Validar<BloqueioRequest>()
            .WithSummary("Cria (sem profissional = empresa toda). A resposta lista agendamentos que ficaram por cima; nada é cancelado sozinho.");
        b.MapDelete("/{id:guid}", async (Guid id, ServicoBloqueios s, CancellationToken ct) =>
        {
            await s.ExcluirAsync(id, ct);
            return TypedResults.NoContent();
        });
    }
}
