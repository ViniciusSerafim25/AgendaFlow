using AgendaFlow.Application.Abstracoes;

namespace AgendaFlow.Api.Infra;

/// <summary>Empresa atual = claim "empresa_id" do token do usuário logado (emitido na etapa de autenticação).</summary>
internal sealed class EmpresaDoUsuario(IHttpContextAccessor http) : IEmpresaAtual
{
    public const string Claim = "empresa_id";

    public Guid? EmpresaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(Claim)?.Value, out var id) ? id : null;
}
