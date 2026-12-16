using System.ComponentModel.DataAnnotations;

namespace AgendaFlow.Infrastructure.Identidade;

/// <summary>Seção "Jwt" da configuração. A chave nunca vai para o repositório (user-secrets / variável de ambiente).</summary>
public sealed class OpcoesJwt
{
    public const string Secao = "Jwt";

    [Required] public string Emissor { get; set; } = "agendaflow";
    [Required] public string Publico { get; set; } = "agendaflow";

    /// <summary>Chave HMAC-SHA256: pelo menos 32 bytes (256 bits).</summary>
    [Required, MinLength(32, ErrorMessage = "Jwt:Chave precisa ter pelo menos 32 caracteres.")]
    public string Chave { get; set; } = "";

    [Range(1, 60)] public int MinutosAcesso { get; set; } = 15;
    [Range(1, 90)] public int DiasRenovacao { get; set; } = 7;
}
