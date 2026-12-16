using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AgendaFlow.Domain.Empresas;

/// <summary>
/// Endereço da página pública da empresa: agendaflow.com.br/empresa/{slug}.
/// Só letras minúsculas sem acento, números e hífen.
/// </summary>
public static partial class Slug
{
    public const int TamanhoMinimo = 3;
    public const int TamanhoMaximo = 60;

    /// <summary>"Barbearia do Zé" → "barbearia-do-ze".</summary>
    public static string Gerar(string texto)
    {
        var semAcento = new StringBuilder(texto.Length);
        foreach (var c in texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                semAcento.Append(c);

        var slug = ForaDoPadrao().Replace(semAcento.ToString(), "-").Trim('-');
        if (slug.Length > TamanhoMaximo)
            slug = slug[..TamanhoMaximo].TrimEnd('-');
        return slug;
    }

    public static bool EhValido(string? slug) =>
        slug is { Length: >= TamanhoMinimo and <= TamanhoMaximo } && Formato().IsMatch(slug);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex ForaDoPadrao();

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Formato();
}
