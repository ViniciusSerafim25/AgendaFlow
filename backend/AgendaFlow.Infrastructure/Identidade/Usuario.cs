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
}

/// <summary>Gravado no banco: não renumere.</summary>
public enum PapelUsuario
{
    /// <summary>Quem criou a empresa: tudo, inclusive configurações e usuários.</summary>
    Dono = 0,
    /// <summary>Agenda, clientes e atendimentos; sem configurações da empresa.</summary>
    Recepcao = 1,
}
