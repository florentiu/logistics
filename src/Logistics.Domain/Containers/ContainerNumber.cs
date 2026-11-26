using System.Text.RegularExpressions;

namespace Logistics.Domain.Containers;

/// <summary>
/// Codul unui container maritim (ISO 6346): trei litere ale proprietarului, U, J sau Z, șase cifre
/// și cifra de control („MSKU1234565”). Se scrie cu litere mari, fără spații sau liniuțe.
/// </summary>
public sealed partial record ContainerNumber
{
    private ContainerNumber(string value) => Value = value;

    public string Value { get; }

    /// <summary>Codul scris de om („mrsu 685942-7”), verificat cu cifra de control.</summary>
    /// <exception cref="InvalidContainerException">Nu are forma unui cod sau cifra de control nu se potrivește.</exception>
    public static ContainerNumber Parse(string? text)
    {
        var value = Separators().Replace(text ?? "", "").ToUpperInvariant();
        if (!Shape().IsMatch(value))
        {
            throw new InvalidContainerException($"„{text?.Trim()}” nu e un cod de container: 4 litere și 7 cifre, de pildă MSKU1234565.");
        }
        if (CheckDigit(value) != value[10] - '0')
        {
            throw new InvalidContainerException($"{value}: cifra de control nu se potrivește. Verifică codul.");
        }

        return new ContainerNumber(value);
    }

    public override string ToString() => Value;

    // ISO 6346: fiecare literă are o valoare (A = 10 … Z = 38, fără multiplii lui 11), fiecare
    // caracter se înmulțește cu 2 la puterea poziției, iar restul împărțirii sumei la 11 (10 → 0) e cifra
    private static int CheckDigit(string value)
    {
        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            sum += Worth(value[i]) << i;
        }

        return sum % 11 % 10;
    }

    private static int Worth(char c)
    {
        if (char.IsAsciiDigit(c))
        {
            return c - '0';
        }
        var worth = 10 + (c - 'A');

        return worth + ((worth - 1) / 10); // 11, 22 și 33 se sar
    }

    [GeneratedRegex(@"[\s\-./]")]
    private static partial Regex Separators();

    [GeneratedRegex("^[A-Z]{3}[UJZ][0-9]{7}$")]
    private static partial Regex Shape();
}
