namespace Logistics.Domain.Shared;

/// <summary>Cantitățile de marfă: cu cel mult 3 zecimale, cât păstrează tabelele (<c>numeric(…, 3)</c>).</summary>
public static class Quantities
{
    public const int Decimals = 3;

    /// <summary>Se poate păstra întocmai (are cel mult <see cref="Decimals"/> zecimale)?</summary>
    public static bool IsExact(decimal quantity) => decimal.Round(quantity, Decimals) == quantity;

    /// <summary>Fără zerourile de la coadă (20.000 din bază → 20), cum se scrie în JSON.</summary>
    public static decimal Normalized(decimal quantity) => quantity / 1.000000000000000000000000000000000m;
}
