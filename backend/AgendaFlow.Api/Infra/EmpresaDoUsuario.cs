using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure.Identidade;

namespace AgendaFlow.Api.Infra;

/// <summary>
/// Empresa atual da requisição:
/// - página pública: a do endereço (/api/publico/{slug}), posta pelo <see cref="FiltroEmpresaPublica"/>;
/// - painel: a do claim "empresa_id" do token do usuário logado.
/// O endereço vem primeiro: um dono logado abrindo a página de outra empresa vê a outra empresa, não a sua.
/// </summary>
internal sealed class EmpresaDoUsuario(IHttpContextAccessor http) : IEmpresaAtual
{
    public const string ChavePublica = "agendaflow:empresa-publica";

    public Guid? EmpresaId
    {
        get
        {
            var contexto = http.HttpContext;
            if (contexto?.Items[ChavePublica] is Guid publica) return publica;
            return Guid.TryParse(contexto?.User.FindFirst(ClaimsAgendaFlow.EmpresaId)?.Value, out var id) ? id : null;
        }
    }
}

/// <summary>Resolve o slug do endereço para a empresa; slug desconhecido é 404.</summary>
internal sealed class FiltroEmpresaPublica(Application.Abstracoes.IAppDbContext db) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        var slug = http.GetRouteValue("slug") as string ?? "";
        var empresaId = await Application.Publico.ServicoPaginaPublica.EmpresaDoSlugAsync(db, slug.ToLowerInvariant(), http.RequestAborted)
            ?? throw new Application.Comum.NaoEncontradoException("Página não encontrada. Confira o endereço.");
        http.Items[EmpresaDoUsuario.ChavePublica] = empresaId;
        return await next(ctx);
    }
}
