using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Clientes;

namespace AgendaFlow.Api.Endpoints;

/// <summary>Clientes da empresa. Dono e recepção cuidam do cadastro.</summary>
public static class ClientesEndpoints
{
    public static void MapClientes(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/clientes").WithTags("Clientes");

        g.MapGet("/", (string? busca, int? pagina, int? tamanho, ServicoClientes s, CancellationToken ct) =>
                s.ListarAsync(busca, pagina, tamanho, ct))
            .WithSummary("Lista paginada, com busca por nome, e-mail ou telefone.");
        g.MapGet("/{id:guid}", (Guid id, ServicoClientes s, CancellationToken ct) => s.ObterAsync(id, ct))
            .WithName("ObterCliente");
        g.MapGet("/{id:guid}/agendamentos", (Guid id, int? pagina, int? tamanho, ServicoClientes s, CancellationToken ct) =>
                s.HistoricoAsync(id, pagina, tamanho, ct))
            .WithSummary("Histórico do cliente (mais recentes primeiro) e um resumo: atendimentos, faltas, total gasto, próximo horário.");
        g.MapPost("/", async (ClienteRequest pedido, ServicoClientes s, CancellationToken ct) =>
            {
                var cliente = await s.CriarAsync(pedido, ct);
                return TypedResults.CreatedAtRoute(cliente, "ObterCliente", new { id = cliente.Id });
            })
            .Validar<ClienteRequest>()
            .WithSummary("Cadastra. Telefone repetido → 409 com o clienteId de quem já usa o número.");
        g.MapPut("/{id:guid}", (Guid id, ClienteRequest pedido, ServicoClientes s, CancellationToken ct) =>
                s.AtualizarAsync(id, pedido, ct))
            .Validar<ClienteRequest>();
        g.MapDelete("/{id:guid}", async (Guid id, ServicoClientes s, CancellationToken ct) =>
            {
                await s.ExcluirAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Exclui quem nunca teve agendamento (senão, 409).");
    }
}
