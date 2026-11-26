using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Cât e ocupată o locație, după trei măsuri, fiecare cu cât încape în ea (<see cref="LocationSpace"/>):
/// paleții (produsele cu bucăți pe palet; un palet început e un palet), volumul și greutatea (din
/// paletul plin din fișă, împărțit la bucățile de pe el; greutatea, la locațiile cu sarcină). O măsură pe care n-o are
/// niciun produs de pe locație e null; <see cref="Unknown"/>: câte produse n-au nimic în fișă
/// (ocuparea e cel puțin cât arată).
/// </summary>
public sealed record LocationFill(LocationSpace Space, int? Pallets, double? Volume, decimal? Weight, int Unknown)
{
    private const double Tolerance = 1e-9;

    public double? PalletRatio => Pallets is { } used && Space.Pallets is { } room ? (double)used / room : null;

    public double? VolumeRatio => Volume is { } used && Space.Volume > 0 ? used / Space.Volume : null;

    public double? WeightRatio => Weight is { } used && Space.MaxLoad is { } max ? (double)(used / max) : null;

    /// <summary>Ocuparea (1 = plină): cea mai mare dintre măsurile care se știu; null dacă nu se știe niciuna.</summary>
    public double? Ratio => new[] { PalletRatio, VolumeRatio, WeightRatio }.Where(r => r is not null).Max();

    public bool IsFull => Ratio >= 1 - Tolerance;

    public bool IsOver => Ratio > 1 + Tolerance;

    /// <summary>Ocuparea în procente (rotunjită), sau null dacă nu se știe.</summary>
    public int? Percent => Ratio is { } ratio ? (int)Math.Round(ratio * 100, MidpointRounding.AwayFromZero) : null;

    /// <summary>Măsura cea mai plină, pentru om: „3 paleți din 2”, „1,4 din 1,2 m³”, „1.250 din 1.000 kg”.</summary>
    public string? Worst() => Measures().OrderByDescending(m => m.Ratio).Select(m => m.Text).FirstOrDefault();

    /// <summary>
    /// Toată ocuparea, pentru om: „75% ocupat · 2 paleți din 2 · 500 din 1.000 kg · un produs fără
    /// fișă”; null pentru o locație goală.
    /// </summary>
    public string? Describe()
    {
        List<string> parts = [];
        if (Percent is { } percent)
        {
            parts.Add($"{percent}% ocupat");
            parts.AddRange(Measures().Select(m => m.Text));
        }
        if (Unknown > 0)
        {
            parts.Add((Unknown == 1 ? "un produs fără fișă" : $"{RomanianFormat.Count(Unknown)} produse fără fișă") + (Percent is null ? ": ocuparea nu se știe" : ""));
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : null;
    }

    private IEnumerable<(double Ratio, string Text)> Measures()
    {
        if (PalletRatio is { } pallets)
        {
            yield return (pallets, $"{Plural(Pallets ?? 0, "palet", "paleți")} din {Space.Pallets}");
        }
        if (VolumeRatio is { } volume)
        {
            yield return (volume, $"{RomanianFormat.Number(Volume ?? 0, 2)} din {RomanianFormat.Number(Space.Volume, 2)} m³");
        }
        if (WeightRatio is { } weight)
        {
            yield return (weight, $"{RomanianFormat.Quantity(decimal.Round(Weight ?? 0, 1))} din {RomanianFormat.Count(Space.MaxLoad ?? 0)} kg");
        }
    }

    private static string Plural(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{RomanianFormat.Count(n)} {(n >= 20 && (n % 100 == 0 || n % 100 >= 20) ? "de " : "")}{many}";
}

/// <summary>
/// Capacitatea locațiilor, din spațiul lor și fișele produselor: cât sunt de ocupate și cât mai
/// încape dintr-un produs. Ce nu se știe nu oprește nimic: un produs fără fișă încape oriunde.
/// </summary>
public static class Capacity
{
    /// <summary>Cât e ocupată locația cu marfa dată (produsul și cantitatea).</summary>
    public static LocationFill Fill(LocationSpace space, IEnumerable<(string Product, decimal Quantity)> stock, IReadOnlyDictionary<string, ProductSheet> sheets)
    {
        int? pallets = null;
        double? volume = null;
        decimal? weight = null;
        var unknown = 0;
        foreach (var (product, quantity) in Merge(stock))
        {
            var sheet = sheets.GetValueOrDefault(product);
            if (sheet is not { IsUseful: true })
            {
                unknown++;
                continue;
            }
            if (sheet.PerPallet is { } per)
            {
                pallets = (pallets ?? 0) + (int)Math.Ceiling(quantity / per);
            }
            if (sheet.UnitVolume is { } one)
            {
                volume = (volume ?? 0) + ((double)quantity * one);
            }
            if (sheet.UnitWeight is { } kg)
            {
                weight = (weight ?? 0) + (quantity * kg);
            }
        }

        return new LocationFill(space, pallets, volume, weight, unknown);
    }

    /// <summary>
    /// Câte bucăți întregi mai încap dintr-un produs pe locația cu marfa dată (0 dacă e plină);
    /// null: nu se știe (produsul n-are în fișă nicio măsură care să se socotească aici).
    /// </summary>
    public static decimal? Room(LocationSpace space, IEnumerable<(string Product, decimal Quantity)> stock, IReadOnlyDictionary<string, ProductSheet> sheets, string productCode)
    {
        if (sheets.GetValueOrDefault(productCode) is not { } sheet)
        {
            return null;
        }
        var merged = Merge(stock).ToList();
        var here = merged.Where(item => item.Product == productCode).Sum(item => item.Quantity);
        var fill = Fill(space, merged, sheets);
        var others = Fill(space, merged.Where(item => item.Product != productCode), sheets);

        List<decimal> limits = [];
        if (space.Pallets is { } pallets && sheet.PerPallet is { } per)
        {
            limits.Add(((pallets - (others.Pallets ?? 0)) * (decimal)per) - here);
        }
        if (sheet.UnitVolume is { } one && one > 0)
        {
            limits.Add((decimal)((space.Volume - (fill.Volume ?? 0)) / one));
        }
        if (space.MaxLoad is { } max && sheet.UnitWeight is { } kg && kg > 0)
        {
            limits.Add((max - (fill.Weight ?? 0)) / kg);
        }

        return limits.Count == 0 ? null : Math.Max(0, Math.Floor(limits.Min()));
    }

    /// <summary>
    /// Ce oprește punerea marfii pe locație (mesajul, pentru om), sau null dacă încape: cu ea,
    /// locația ar trece peste ce ia.
    /// </summary>
    public static string? Refusal(string code, LocationSpace space, IReadOnlyList<(string Product, decimal Quantity)> stock, IReadOnlyDictionary<string, ProductSheet> sheets, string productCode, decimal quantity, string unit)
    {
        var after = Fill(space, [.. stock, (productCode, quantity)], sheets);
        if (!after.IsOver)
        {
            return null;
        }
        var room = Room(space, stock, sheets, productCode);

        return $"Nu încape pe {code}: ar fi {after.Worst()}. "
            + (room is > 0 ? $"Mai încap {RomanianFormat.Quantity(room.Value)} {unit}." : "Locația e plină.");
    }

    private static IEnumerable<(string Product, decimal Quantity)> Merge(IEnumerable<(string Product, decimal Quantity)> stock) =>
        stock.GroupBy(item => item.Product, StringComparer.Ordinal).Select(group => (group.Key, group.Sum(item => item.Quantity)));
}
