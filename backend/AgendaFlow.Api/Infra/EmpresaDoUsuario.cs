using AgendaFlow.Application.Abstracoes;
using AgendaFlow.Infrastructure.Identidade;

namespace AgendaFlow.Api.Infra;

/// <summary>Empresa atual = claim "empresa_id" do token de acesso do usuário logado.</summary>
internal sealed class EmpresaDoUsuario(IHttpContextAccessor http) : IEmpresaAtual
{
    public Guid? EmpresaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(ClaimsAgendaFlow.EmpresaId)?.Value, out var id) ? id : null;
}
