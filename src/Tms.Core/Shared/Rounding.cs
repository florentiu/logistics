namespace Tms.Shared;

/// <summary>
/// Rotunjirea pentru oameni: jumătatea se duce mai departe de zero (2,675 → 2,68), pe
/// valoarea zecimală a numărului, nu pe cea binară din double (unde 2,675 e 2,67499…).
/// La fel rotunjește și PHP (round, number_format).
/// </summary>
public static class Rounding
{
    private const double DecimalLimit = 7.9e27;

    public static double Round(double value, int digits = 0) =>
        double.IsFinite(value) && Math.Abs(value) < DecimalLimit
            ? (double)Math.Round((decimal)value, digits, MidpointRounding.AwayFromZero)
            : value;
}
