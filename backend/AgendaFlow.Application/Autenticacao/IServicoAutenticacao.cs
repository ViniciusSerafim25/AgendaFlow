namespace AgendaFlow.Application.Autenticacao;

/// <summary>
/// Casos de uso de conta e sessão. Implementado na Infrastructure porque depende do ASP.NET Core Identity
/// (hash de senha, bloqueio, tokens de redefinição). Ver decisão 11 em docs/architecture/decisoes.md.
/// </summary>
public interface IServicoAutenticacao
{
    /// <summary>Cria empresa + usuário dono numa transação e já abre a sessão.</summary>
    Task<SessaoAberta> CadastrarAsync(CadastroRequest pedido, CancellationToken ct = default);

    Task<SessaoAberta> EntrarAsync(LoginRequest pedido, CancellationToken ct = default);

    /// <summary>Troca o token de renovação por um par novo (rotação). Reuso de token antigo revoga a sessão toda.</summary>
    Task<SessaoAberta> RenovarAsync(string tokenRenovacao, CancellationToken ct = default);

    /// <summary>Revoga a sessão do token informado. Não falha se ele já não valer.</summary>
    Task SairAsync(string? tokenRenovacao, CancellationToken ct = default);

    Task<UsuarioLogado> ObterAsync(Guid usuarioId, CancellationToken ct = default);

    /// <summary>Gera o link de redefinição e envia por e-mail. Não revela se o e-mail tem conta.</summary>
    Task EsqueciSenhaAsync(EsqueciSenhaRequest pedido, CancellationToken ct = default);

    /// <summary>Troca a senha pelo link do e-mail e encerra todas as sessões do usuário.</summary>
    Task RedefinirSenhaAsync(RedefinirSenhaRequest pedido, CancellationToken ct = default);

    /// <summary>Convidado cria a senha pelo link (uso único, vale alguns dias) e a sessão já abre.</summary>
    Task<SessaoAberta> AceitarConviteAsync(AceitarConviteRequest pedido, CancellationToken ct = default);

    /// <summary>
    /// Troca a senha do usuário logado conferindo a atual. Encerra as outras sessões; a do
    /// <paramref name="tokenRenovacaoAtual"/> (este navegador) continua.
    /// </summary>
    Task TrocarSenhaAsync(Guid usuarioId, TrocarSenhaRequest pedido, string? tokenRenovacaoAtual, CancellationToken ct = default);
}
