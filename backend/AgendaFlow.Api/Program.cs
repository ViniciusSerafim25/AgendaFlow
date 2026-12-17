using System.Threading.RateLimiting;
using AgendaFlow.Api.Endpoints;
using AgendaFlow.Api.Infra;
using AgendaFlow.Application;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure;
using AgendaFlow.Infrastructure.Identidade;
using AgendaFlow.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<EsquemaBearerOpenApi>());
builder.Services.AddHttpContextAccessor();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IEmpresaAtual, EmpresaDoUsuario>();

// ---- Autenticação: JWT no cabeçalho Authorization: Bearer ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
// Lê as opções validadas (Jwt:Chave obrigatória, com 32+ caracteres): sem chave a API não sobe.
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<OpcoesJwt>>((o, opcoes) =>
    {
        var jwt = opcoes.Value;
        o.MapInboundClaims = false; // mantém "sub", "empresa_id", "papel" com os nomes do token
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emissor,
            ValidAudience = jwt.Publico,
            IssuerSigningKey = GeradorTokens.Chave(jwt),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimsAgendaFlow.Nome,
            RoleClaimType = ClaimsAgendaFlow.Papel,
        };
    });

// ---- Autorização: tudo exige login, salvo o que for marcado AllowAnonymous ----
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Politicas.Dono, p => p.RequireRole(nameof(PapelUsuario.Dono)));

// ---- Limites por IP: rotas de conta (força bruta, cadastro em massa) e página pública (robôs marcando) ----
var authPorMinuto = builder.Configuration.GetValue("Limites:AuthPorMinuto", 10);
var publicoAlteracoesPorMinuto = builder.Configuration.GetValue("Limites:PublicoAlteracoesPorMinuto", 10);
var publicoConsultasPorMinuto = builder.Configuration.GetValue("Limites:PublicoConsultasPorMinuto", 120);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthEndpoints.PoliticaLimite, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPorMinuto, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(PublicoEndpoints.PoliticaAlteracao, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicoAlteracoesPorMinuto, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(PublicoEndpoints.PoliticaConsulta, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicoConsultasPorMinuto, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("banco");

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Banco:AplicarMigrationsAoIniciar"))
{
    using var escopo = app.Services.CreateScope();
    await escopo.ServiceProvider.GetRequiredService<InicializadorBanco>().AplicarMigrationsAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Documento OpenAPI em /openapi/v1.json e a interface do Swagger em /swagger.
    // A interface é middleware (não endpoint): fica antes da autorização para não cair na política padrão.
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "AgendaFlow API v1"));
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Tudo sob /api: o frontend e o proxy de produção encaminham só esse prefixo para cá.
var api = app.MapGroup("/api");
api.MapHealthChecks("/health").AllowAnonymous().WithTags("Sistema");
api.MapAuth();
api.MapClientes();
api.MapServicos();
api.MapProfissionais();
api.MapAgenda();
api.MapPublico();
api.MapEmpresa();

app.Run();

/// <summary>Visível para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
