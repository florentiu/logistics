using System.Globalization;

namespace Tms.Shared;

/// <summary>
/// Un număr, pentru oameni, cu zecimale fixe: <c>number_format($n, $zecimale, ',', '.')</c> din PHP
/// („1.234,5”). Jumătatea se duce mai departe de zero, pe valoarea zecimală (2,45 → 2,5), iar un
/// zero negativ e zero („0,0”, nu „-0,0”), ca în PHP.
/// </summary>
public static class Numbers
{
    private static readonly NumberFormatInfo Romanian = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    // prin decimal: rotunjirea pe valoarea zecimală; un zero rotunjit de la un număr negativ se scrie tot fără semn
    public static string Format(double value, int decimals = 0) =>
        Math.Round((decimal)value, decimals, MidpointRounding.AwayFromZero)
            .ToString(decimals == 0 ? "#,0" : "#,0." + new string('0', decimals), Romanian);
}
