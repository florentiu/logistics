namespace Logistics.Domain.Warehouse.Rotation;

/// <summary>
/// Regulile de rotație a stocului pe care le știe depozitul. Fiecare produs are una (pe fișa lui,
/// <see cref="Products.ProductSheet.Rotation"/>), altfel pe cea implicită din Setări (de la început,
/// <see cref="Default"/>, FEFO). Cine alege regula unui produs: <see cref="RotationPolicy"/>.
/// </summary>
public static class StockRotation
{
    /// <summary>Cea mai lungă cheie.</summary>
    public const int KeyMaxLength = 20;

    /// <summary>Întâi ce expiră (First Expired, First Out), apoi marfa cea mai veche.</summary>
    public static RotationRule Fefo { get; } = new FefoRule();

    /// <summary>Întâi ce a intrat primul (First In, First Out).</summary>
    public static RotationRule Fifo { get; } = new FifoRule();

    /// <summary>Întâi ce a intrat ultimul (Last In, First Out).</summary>
    public static RotationRule Lifo { get; } = new LifoRule();

    /// <summary>Cât mai puține locații pe listă: întâi una care are toată cantitatea.</summary>
    public static RotationRule FewestStops { get; } = new FewestStopsRule();

    /// <summary>Întâi locațiile cu cea mai puțină marfă: se golesc și se eliberează.</summary>
    public static RotationRule EmptyFirst { get; } = new EmptyFirstRule();

    /// <summary>Întâi nivelurile de jos, apoi în ordinea drumului de culegere.</summary>
    public static RotationRule AtHand { get; } = new AtHandRule();

    /// <summary>Toate, în ordinea în care se arată.</summary>
    public static IReadOnlyList<RotationRule> All { get; } = [Fefo, Fifo, Lifo, FewestStops, EmptyFirst, AtHand];

    /// <summary>Regula de la început, până se alege alta în Setări.</summary>
    public static RotationRule Default => Fefo;

    /// <summary>Regula cu cheia dată (fără să conteze literele mari), sau null.</summary>
    public static RotationRule? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(rule => string.Equals(rule.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Cheile, pentru mesaje: „fefo, fifo, lifo …”.</summary>
    public static string Keys => string.Join(", ", All.Select(rule => rule.Key));

    private sealed class FefoRule : RotationRule
    {
        public override string Key => "fefo";

        public override string Title => "FEFO — întâi ce expiră";

        public override string Label => "FEFO";

        public override string Description => "Întâi lotul care expiră cel mai repede (cele fără dată la urmă), apoi marfa cea mai veche. Pentru marfa cu termen: alimente, farma, cosmetice.";

        public override int CompareLots(LotFacts a, LotFacts b) => ByExpiry(a, b);
    }

    private sealed class FifoRule : RotationRule
    {
        public override string Key => "fifo";

        public override string Title => "FIFO — întâi ce a intrat primul";

        public override string Label => "FIFO";

        public override string Description => "Întâi marfa cea mai veche, după ora recepției, oricare ar fi data expirării.";

        public override int CompareLots(LotFacts a, LotFacts b) => ByReceipt(a, b);
    }

    private sealed class LifoRule : RotationRule
    {
        public override string Key => "lifo";

        public override string Title => "LIFO — întâi ce a intrat ultimul";

        public override string Label => "LIFO";

        public override string Description => "Întâi marfa cea mai nouă. Pentru marfa care nu se învechește, stivuită: ce e deasupra pleacă primul (materiale de construcții, vrac).";

        public override int CompareLots(LotFacts a, LotFacts b)
        {
            var since = b.Since.CompareTo(a.Since);
            return since != 0 ? since : string.CompareOrdinal(a.Batch, b.Batch);
        }
    }

    private sealed class FewestStopsRule : RotationRule
    {
        public override string Key => "fewest-stops";

        public override string Title => "Cât mai puține opriri";

        public override string Label => "Puține opriri";

        public override string Description => "Întâi o locație care are toată cantitatea (dintre ele, cea cu marfa care expiră întâi), altfel cele mai pline: culegerea trece pe la cât mai puține rafturi. Dintr-o locație, loturile pleacă după FEFO.";

        public override int CompareLots(LotFacts a, LotFacts b) => ByExpiry(a, b);

        public override IEnumerable<StockSource> OrderSources(IReadOnlyList<StockSource> sources, decimal need)
        {
            var fefo = Comparer<LotFacts>.Create(CompareLots);
            return sources
                .OrderBy(source => source.Free >= need ? 0 : 1)
                .ThenBy(source => source.Free >= need ? 0 : -source.Free) // fără una întreagă: cele mai pline întâi
                .ThenBy(First, fefo)
                .ThenBy(source => source.Location, StringComparer.Ordinal);
        }
    }

    private sealed class EmptyFirstRule : RotationRule
    {
        public override string Key => "empty-first";

        public override string Title => "Golește rafturile";

        public override string Label => "Golește rafturile";

        public override string Description => "Întâi locațiile cu cea mai puțină marfă, ca să se elibereze pentru recepții noi. Dintr-o locație, loturile pleacă după FEFO.";

        public override int CompareLots(LotFacts a, LotFacts b) => ByExpiry(a, b);

        public override IEnumerable<StockSource> OrderSources(IReadOnlyList<StockSource> sources, decimal need) =>
            sources.OrderBy(source => source.Free).ThenBy(First, Comparer<LotFacts>.Create(CompareLots)).ThenBy(source => source.Location, StringComparer.Ordinal);
    }

    private sealed class AtHandRule : RotationRule
    {
        public override string Key => "at-hand";

        public override string Title => "La îndemână";

        public override string Label => "La îndemână";

        public override bool UsesRoute => true;

        public override string Description => "Întâi nivelurile de jos (fără furcile sus), apoi locațiile în ordinea drumului de culegere. Dintr-o locație, loturile pleacă după FEFO.";

        public override int CompareLots(LotFacts a, LotFacts b) => ByExpiry(a, b);

        public override IEnumerable<StockSource> OrderSources(IReadOnlyList<StockSource> sources, decimal need) =>
            sources.OrderBy(source => source.Level).ThenBy(source => source.RouteIndex).ThenBy(First, Comparer<LotFacts>.Create(CompareLots)).ThenBy(source => source.Location, StringComparer.Ordinal);
    }
}
