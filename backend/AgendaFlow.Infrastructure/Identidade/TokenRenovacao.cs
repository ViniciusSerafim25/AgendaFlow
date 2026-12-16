namespace AgendaFlow.Infrastructure.Identidade;

/// <summary>
/// Token de renovação de sessão. Só o hash SHA-256 fica no banco: quem ler a tabela não consegue usar os tokens.
/// Cada uso gera um token novo da mesma <see cref="Familia"/> (rotação). Se um token já usado ou revogado
/// voltar a aparecer, alguém o copiou: a família inteira é revogada e a pessoa precisa entrar de novo.
/// </summary>
public sealed class TokenRenovacao
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    /// <summary>SHA-256 do valor entregue no cookie.</summary>
    public byte[] Hash { get; set; } = [];
    /// <summary>Uma família por login: todos os tokens gerados por rotação a partir dele.</summary>
    public Guid Familia { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset ExpiraEm { get; set; }
    /// <summary>Trocado por um novo (rotação). Usar de novo = reuso.</summary>
    public DateTimeOffset? UsadoEm { get; set; }
    public DateTimeOffset? RevogadoEm { get; set; }
}
