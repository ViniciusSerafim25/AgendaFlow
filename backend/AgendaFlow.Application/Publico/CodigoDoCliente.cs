using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace AgendaFlow.Application.Publico;

/// <summary>
/// Código secreto do link do cliente: 144 bits aleatórios em base64url (24 caracteres, cabe numa URL).
/// O banco guarda só o SHA-256; com aleatoriedade desse tamanho, não precisa de sal nem de hash lento.
/// </summary>
internal static class CodigoDoCliente
{
    public const int Tamanho = 24;

    public static (string Texto, byte[] Hash) Gerar()
    {
        var texto = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(18));
        return (texto, Hash(texto));
    }

    public static byte[] Hash(string texto) => SHA256.HashData(Encoding.UTF8.GetBytes(texto));

    /// <summary>Formato de um código nosso (evita ir ao banco com lixo).</summary>
    public static bool Valido(string? texto) =>
        texto is { Length: Tamanho } && texto.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
