namespace AgendaFlow.Application.Equipe;

/// <summary>Situação de um usuário da equipe.</summary>
public static class SituacaoUsuario
{
    public const string Ativo = "Ativo";
    /// <summary>Convidado que ainda não criou a senha.</summary>
    public const string ConvitePendente = "ConvitePendente";
    public const string Desativado = "Desativado";
}

public sealed record MembroDaEquipe(
    Guid Id, string Nome, string Email, string Papel, string Situacao, DateTimeOffset CriadoEm, bool EhVoce);

/// <summary>Papel: "Dono" ou "Recepcao".</summary>
public sealed record ConviteRequest(string Nome, string Email, string Papel);

/// <summary>
/// O link do convite volta para o dono copiar e mandar (até haver envio de e-mail de verdade, etapa 9).
/// Uma vez só: depois de criar a senha, não vale mais.
/// </summary>
public sealed record ConviteCriado(MembroDaEquipe Membro, string Link, DateTimeOffset ExpiraEm);
