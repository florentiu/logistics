using System.Globalization;

namespace Logistics.Domain.Shared;

/// <summary>
/// Numerele pentru oameni, în formatul românesc (cultura <c>ro-RO</c>): punct la mii, virgulă la
/// zecimale („1.234”, „12,5”). Pentru cod (atribute <c>data-</c>, CSS, JSON) numerele se scriu
/// cu <see cref="CultureInfo.InvariantCulture"/>.
/// </summary>
public static class RomanianFormat
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("ro-RO");

    /// <summary>Un număr întreg: „1.234”.</summary>
    public static string Count(long count) => count.ToString("N0", Culture);

    /// <summary>O măsură cu zecimale fixe (volumul, capacitatea): „12,5”.</summary>
    public static string Number(double value, int decimals) =>
        value.ToString(string.Create(CultureInfo.InvariantCulture, $"N{decimals}"), Culture);

    /// <summary>O cantitate de marfă, cu zecimalele ei și fără zerouri la coadă: „1.150”, „2,5”, „0,125”.</summary>
    public static string Quantity(decimal quantity) => quantity.ToString("#,0.###", Culture);
}
