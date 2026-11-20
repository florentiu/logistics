using System.Globalization;

namespace Tms.Shared;

/// <summary>O cantitate, pentru oameni: fără zecimale dacă e întreagă („1.150”), altfel cu două („2,50”).</summary>
public static class Quantity
{
    private static readonly NumberFormatInfo Romanian = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    public static string Format(double quantity)
    {
        var whole = quantity % 1.0 == 0.0;

        // Prin decimal, ca 2,675 să se rotunjească la 2,68 (cum îl scriu oamenii), nu la 2,67
        // (cum e de fapt păstrat în double).
        var rounded = Math.Round((decimal)quantity, whole ? 0 : 2, MidpointRounding.AwayFromZero);

        return rounded.ToString(whole ? "#,0" : "#,0.00", Romanian);
    }
}
