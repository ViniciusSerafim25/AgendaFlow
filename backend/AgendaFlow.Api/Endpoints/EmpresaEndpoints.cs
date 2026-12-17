using System.Security.Claims;
using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Configuracoes;
using AgendaFlow.Application.Dashboard;
using AgendaFlow.Application.Equipe;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AgendaFlow.Api.Endpoints;

/// <summary>Só o dono: números do mês (faturamento), configurações da empresa e usuários da equipe.</summary>
public static class EmpresaEndpoints
{
    public static void MapEmpresa(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard/mes", (string? mes, ServicoDashboard s, CancellationToken ct) => s.MesAsync(mes, ct))
            .RequireAuthorization(Politicas.Dono)
            .WithTags("Dashboard")
            .WithSummary("Números do mês (aaaa-mm; vazio = mês atual no fuso da empresa) comparados com o anterior.");

        var config = api.MapGroup("/empresa").WithTags("Configurações").RequireAuthorization(Politicas.Dono);
        config.MapGet("/", (ServicoConfiguracoes s, CancellationToken ct) => s.ObterAsync(ct));
        config.MapPut("/", (ConfiguracoesRequest pedido, ServicoConfiguracoes s, CancellationToken ct) => s.AtualizarAsync(pedido, ct))
            .Validar<ConfiguracoesRequest>()
            .WithSummary("Dados e preferências do agendamento online. Versão desatualizada → 409.");

        var equipe = api.MapGroup("/equipe").WithTags("Equipe").RequireAuthorization(Politicas.Dono);
        equipe.MapGet("/", (ClaimsPrincipal u, IServicoEquipe s, CancellationToken ct) => s.ListarAsync(Eu(u), ct));
        equipe.MapPost("/", async (ConviteRequest pedido, ClaimsPrincipal u, IServicoEquipe s, CancellationToken ct) =>
                TypedResults.Created("/api/equipe", await s.ConvidarAsync(Eu(u), pedido, ct)))
            .Validar<ConviteRequest>()
            .WithSummary("Cria o acesso sem senha e devolve o link de convite (3 dias, uso único).");
        equipe.MapPost("/{id:guid}/convite", (Guid id, ClaimsPrincipal u, IServicoEquipe s, CancellationToken ct) =>
                s.RenovarConviteAsync(Eu(u), id, ct))
            .WithSummary("Link novo para quem ainda não criou a senha; o anterior deixa de valer.");
        equipe.MapPost("/{id:guid}/desativar", (Guid id, ClaimsPrincipal u, IServicoEquipe s, CancellationToken ct) =>
                s.DesativarAsync(Eu(u), id, ct))
            .WithSummary("Corta o acesso e encerra as sessões. Não vale para si mesmo nem para o último dono.");
        equipe.MapPost("/{id:guid}/reativar", (Guid id, ClaimsPrincipal u, IServicoEquipe s, CancellationToken ct) =>
                s.ReativarAsync(Eu(u), id, ct));
    }

    /// <summary>Id do usuário logado (a política de dono já garantiu o login).</summary>
    internal static Guid Eu(ClaimsPrincipal u) => Guid.Parse(u.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
