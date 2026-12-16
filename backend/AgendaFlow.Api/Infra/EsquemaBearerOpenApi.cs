using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace AgendaFlow.Api.Infra;

/// <summary>Declara o JWT no documento OpenAPI: o Swagger ganha o botão "Authorize" para colar o token.</summary>
internal sealed class EsquemaBearerOpenApi : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument documento, OpenApiDocumentTransformerContext contexto, CancellationToken ct)
    {
        documento.Info.Title = "AgendaFlow API";
        documento.Components ??= new OpenApiComponents();
        documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        documento.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Token de acesso de /api/auth/login (campo tokenAcesso).",
        };
        documento.Security ??= [];
        documento.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", documento)] = [],
        });
        return Task.CompletedTask;
    }
}
