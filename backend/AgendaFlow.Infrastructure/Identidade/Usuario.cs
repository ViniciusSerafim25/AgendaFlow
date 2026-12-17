using Microsoft.AspNetCore.Identity;

namespace AgendaFlow.Infrastructure.Identidade;

/// <summary>
/// Login do painel administrativo (ASP.NET Core Identity: hash de senha, bloqueio por tentativas).
/// Fica na Infrastructure porque depende do Identity; o Domain não precisa conhecer usuários.
/// </summary>
public sealed class Usuario : IdentityUser<Guid>
{
    public const int NomeMaximo = 120;

    public Guid EmpresaId { get; set; }
    public string Nome { get; set; } = "";
    public PapelUsuario Papel { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    /// <summary>
    /// Acesso desligado pelo dono: não entra, não renova a sessão, não redefine a senha. Campo próprio (e não o
    /// bloqueio do Identity) porque a redefinição de senha destrava o bloqueio, o que reativaria a conta.
    /// </summary>
    public DateTimeOffset? DesativadoEm { get; set; }

    public bool Ativo => DesativadoEm is null;
    /// <summary>Convidado que ainda não abriu o link e criou a senha.</summary>
    public bool ConvitePendente => PasswordHash is null;
}

/// <summary>Gravado no banco: não renumere.</summary>
public enum PapelUsuario
{
    /// <summary>Quem criou a empresa: tudo, inclusive configurações e usuários.</summary>
    Dono = 0,
    /// <summary>Agenda, clientes e atendimentos; sem configurações da empresa.</summary>
    Recepcao = 1,
}
