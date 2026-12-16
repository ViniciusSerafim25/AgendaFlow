namespace AgendaFlow.Domain.Comum;

/// <summary>Telefones são guardados só com dígitos, para "(11) 99999-0000" e "11999990000" serem o mesmo.</summary>
public static class Telefone
{
    public const int DigitosMinimos = 10; // DDD + número fixo
    public const int DigitosMaximos = 13; // com código do país (55)

    public static string Normalizar(string telefone) => new(telefone.Where(char.IsAsciiDigit).ToArray());

    public static bool EhValido(string? telefone) =>
        telefone is not null && Normalizar(telefone).Length is >= DigitosMinimos and <= DigitosMaximos;
}
