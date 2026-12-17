using System.Security.Claims;
using AgendaFlow.Api.Infra;
using AgendaFlow.Application.Autenticacao;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AgendaFlow.Api.Endpoints;

/// <summary>
/// Conta e sessão. O token de acesso (JWT) vai no corpo da resposta; o de renovação vai num cookie
/// HttpOnly que só é enviado para /api/auth (o JavaScript da página nunca o vê).
/// </summary>
public static class AuthEndpoints
{
    public const string PoliticaLimite = "auth";
    public const string CookieRenovacao = "af_renovacao";
    private const string CaminhoCookie = "/api/auth";

    public static void MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Autenticação");

        auth.MapPost("/cadastro", Cadastrar).Validar<CadastroRequest>()
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Cria a empresa e o usuário dono, e já abre a sessão.");
        auth.MapPost("/login", Entrar).Validar<LoginRequest>()
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Abre a sessão com e-mail e senha.");
        auth.MapPost("/renovar", Renovar)
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Troca o token de renovação (cookie) por um novo par de tokens.");
        auth.MapPost("/sair", Sair)
            .AllowAnonymous()
            .WithSummary("Encerra a sessão: revoga o token de renovação e apaga o cookie.");
        auth.MapGet("/eu", Eu)
            .WithSummary("Usuário logado e a empresa dele.");
        auth.MapPost("/esqueci-senha", EsqueciSenha).Validar<EsqueciSenhaRequest>()
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Envia o link para criar uma senha nova. Responde igual tendo conta ou não.");
        auth.MapPost("/redefinir-senha", RedefinirSenha).Validar<RedefinirSenhaRequest>()
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Troca a senha pelo link do e-mail e encerra todas as sessões abertas.");
        auth.MapPost("/convite", AceitarConvite).Validar<AceitarConviteRequest>()
            .AllowAnonymous().RequireRateLimiting(PoliticaLimite)
            .WithSummary("Quem foi convidado cria a senha pelo link e a sessão já abre.");
        auth.MapPost("/senha", TrocarSenha).Validar<TrocarSenhaRequest>()
            .RequireRateLimiting(PoliticaLimite)
            .WithSummary("Troca a própria senha (confere a atual). As outras sessões caem; esta continua.");
    }

    private static async Task<IResult> Cadastrar(CadastroRequest pedido, IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        var sessao = await servico.CadastrarAsync(pedido, ct);
        GravarCookie(http, sessao);
        return Results.Created("/api/auth/eu", sessao.Sessao);
    }

    private static async Task<IResult> Entrar(LoginRequest pedido, IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        var sessao = await servico.EntrarAsync(pedido, ct);
        GravarCookie(http, sessao);
        return Results.Ok(sessao.Sessao);
    }

    private static async Task<IResult> Renovar(IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        if (http.Request.Cookies[CookieRenovacao] is not { Length: > 0 } token)
            return Results.Problem("Sua sessão expirou. Entre novamente.", statusCode: StatusCodes.Status401Unauthorized);
        try
        {
            var sessao = await servico.RenovarAsync(token, ct);
            GravarCookie(http, sessao);
            return Results.Ok(sessao.Sessao);
        }
        catch
        {
            ApagarCookie(http); // cookie que não vale mais não fica no navegador
            throw;
        }
    }

    private static async Task<IResult> Sair(IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        await servico.SairAsync(http.Request.Cookies[CookieRenovacao], ct);
        ApagarCookie(http);
        return Results.NoContent();
    }

    private static async Task<IResult> Eu(ClaimsPrincipal usuario, IServicoAutenticacao servico, CancellationToken ct) =>
        Guid.TryParse(usuario.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? Results.Ok(await servico.ObterAsync(id, ct))
            : Results.Unauthorized();

    private static async Task<IResult> EsqueciSenha(EsqueciSenhaRequest pedido, IServicoAutenticacao servico, CancellationToken ct)
    {
        await servico.EsqueciSenhaAsync(pedido, ct);
        return Results.Accepted(value: new { mensagem = "Se houver uma conta com este e-mail, enviamos o link para criar uma senha nova." });
    }

    private static async Task<IResult> RedefinirSenha(RedefinirSenhaRequest pedido, IServicoAutenticacao servico, CancellationToken ct)
    {
        await servico.RedefinirSenhaAsync(pedido, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> AceitarConvite(AceitarConviteRequest pedido, IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        var sessao = await servico.AceitarConviteAsync(pedido, ct);
        GravarCookie(http, sessao);
        return Results.Ok(sessao.Sessao);
    }

    // O cookie de renovação só vai para /api/auth: por isso a troca de senha mora aqui (e sabe qual sessão manter).
    private static async Task<IResult> TrocarSenha(TrocarSenhaRequest pedido, ClaimsPrincipal usuario, IServicoAutenticacao servico, HttpContext http, CancellationToken ct)
    {
        await servico.TrocarSenhaAsync(EmpresaEndpoints.Eu(usuario), pedido, http.Request.Cookies[CookieRenovacao], ct);
        return Results.NoContent();
    }

    // ---------- cookie do token de renovação ----------

    private static CookieOptions Opcoes(HttpContext http, DateTimeOffset? expira) => new()
    {
        HttpOnly = true,
        // Em produção sempre HTTPS; em desenvolvimento (http://localhost) o navegador aceita sem Secure.
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = CaminhoCookie,
        Expires = expira,
        IsEssential = true,
    };

    private static void GravarCookie(HttpContext http, SessaoAberta sessao) =>
        http.Response.Cookies.Append(CookieRenovacao, sessao.TokenRenovacao, Opcoes(http, sessao.RenovacaoExpiraEm));

    private static void ApagarCookie(HttpContext http) =>
        http.Response.Cookies.Delete(CookieRenovacao, Opcoes(http, expira: null));
}
