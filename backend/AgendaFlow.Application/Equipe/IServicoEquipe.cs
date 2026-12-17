namespace AgendaFlow.Application.Equipe;

/// <summary>
/// Usuários da empresa (só o dono). Implementado na Infrastructure porque depende do ASP.NET Core Identity.
/// <paramref name="eu"/> nos métodos é o usuário logado: ninguém desativa a si mesmo, e a empresa sempre
/// tem um dono ativo.
/// </summary>
public interface IServicoEquipe
{
    Task<IReadOnlyList<MembroDaEquipe>> ListarAsync(Guid eu, CancellationToken ct = default);

    Task<ConviteCriado> ConvidarAsync(Guid eu, ConviteRequest pedido, CancellationToken ct = default);

    /// <summary>Gera um link novo para quem ainda não aceitou; o anterior deixa de valer.</summary>
    Task<ConviteCriado> RenovarConviteAsync(Guid eu, Guid id, CancellationToken ct = default);

    /// <summary>Corta o acesso na hora: as sessões abertas caem (o token de acesso já emitido expira em minutos).</summary>
    Task<MembroDaEquipe> DesativarAsync(Guid eu, Guid id, CancellationToken ct = default);

    Task<MembroDaEquipe> ReativarAsync(Guid eu, Guid id, CancellationToken ct = default);
}
