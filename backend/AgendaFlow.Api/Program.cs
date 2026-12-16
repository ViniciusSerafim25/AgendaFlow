using AgendaFlow.Api.Infra;
using AgendaFlow.Application;
using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure;
using AgendaFlow.Infrastructure.Persistencia;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IEmpresaAtual, EmpresaDoUsuario>();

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
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "AgendaFlow API v1"));
}

// Tudo sob /api: o frontend e o proxy de produção encaminham só esse prefixo para cá.
var api = app.MapGroup("/api");
api.MapHealthChecks("/health").WithTags("Sistema");

app.Run();

/// <summary>Visível para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
