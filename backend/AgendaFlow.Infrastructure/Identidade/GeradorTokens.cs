using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AgendaFlow.Infrastructure.Identidade;

/// <summary>Claims do token de acesso lidas pela API.</summary>
public static class ClaimsAgendaFlow
{
    public const string EmpresaId = "empresa_id";
    public const string Papel = "papel";
    public const string Nome = "nome";
}

/// <summary>Gera o token de acesso (JWT) e os tokens de renovação (valor aleatório + hash).</summary>
public sealed class GeradorTokens(IOptions<OpcoesJwt> opcoes, TimeProvider relogio)
{
    private readonly OpcoesJwt _jwt = opcoes.Value;

    public static SymmetricSecurityKey Chave(OpcoesJwt jwt) => new(Encoding.UTF8.GetBytes(jwt.Chave));

    public (string Token, DateTimeOffset ExpiraEm) TokenAcesso(Usuario usuario)
    {
        var agora = relogio.GetUtcNow();
        var expira = agora.AddMinutes(_jwt.MinutosAcesso);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Emissor,
            Audience = _jwt.Publico,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expira.UtcDateTime,
            SigningCredentials = new SigningCredentials(Chave(_jwt), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email ?? ""),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimsAgendaFlow.Nome, usuario.Nome),
                new Claim(ClaimsAgendaFlow.EmpresaId, usuario.EmpresaId.ToString()),
                new Claim(ClaimsAgendaFlow.Papel, usuario.Papel.ToString()),
            ]),
        });
        return (token, expira);
    }

    /// <summary>Valor para o cookie (256 bits aleatórios) e o hash que vai para o banco.</summary>
    public static (string Valor, byte[] Hash) NovoTokenRenovacao()
    {
        var valor = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return (valor, HashDe(valor));
    }

    public static byte[] HashDe(string valor) => SHA256.HashData(Encoding.UTF8.GetBytes(valor));
}
