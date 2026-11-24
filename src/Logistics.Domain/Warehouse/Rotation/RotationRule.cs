namespace Logistics.Domain.Warehouse.Rotation;

/// <summary>Ce știe o regulă de rotație despre un lot: data expirării (null: nu expiră), ora recepției și numărul lui.</summary>
/// <param name="Expires">Data expirării.</param>
/// <param name="Since">Când a intrat în depozit (ora recepției; o mutare o păstrează).</param>
/// <param name="Batch">Numărul lotului (gol: fără lot).</param>
public readonly record struct LotFacts(DateOnly? Expires, DateTimeOffset Since, string Batch)
{
    public static LotFacts Of(StockLot lot) => new(lot.Expires, lot.Since, lot.Batch);
}

/// <summary>
/// O locație de unde se poate lua un produs, pentru o listă de culegere.
/// </summary>
/// <param name="Location">Codul locației.</param>
/// <param name="Free">Cât se poate lua de acolo: marfa neexpirată, fără ce e promis altor liste.</param>
/// <param name="Lots">Loturile bune din locație.</param>
/// <param name="RouteIndex">Locul pe drumul de culegere (mai mic = mai devreme; <see cref="Layout.LayoutPlan.RouteIndex"/>).</param>
/// <param name="Level">Nivelul (1 = jos).</param>
public sealed record StockSource(string Location, decimal Free, IReadOnlyList<LotFacts> Lots, int RouteIndex, int Level);

/// <summary>
/// O regulă de rotație a stocului: în ce ordine pleacă loturile unui produs dintr-o locație (o
/// mișcare fără lot ia din ele așa) și de pe ce locații se ia întâi la culegere. Marfa expirată nu
/// se culege, oricare ar fi regula. Regulile sunt în <see cref="StockRotation"/>; una nouă se face
/// din clasa asta și se adaugă acolo.
/// </summary>
public abstract class RotationRule
{
    private Comparer<LotFacts>? lots;

    /// <summary>Cheia (salvată pe fișa produsului, în setări și în CSV): „fefo”, „fifo” …</summary>
    public abstract string Key { get; }

    /// <summary>Numele, pentru om: „FEFO — întâi ce expiră”.</summary>
    public abstract string Title { get; }

    /// <summary>Numele scurt, pentru tabele: „FEFO”, „La îndemână”.</summary>
    public abstract string Label { get; }

    /// <summary>Ce face, pe scurt.</summary>
    public abstract string Description { get; }

    /// <summary>Ține de drumul de culegere (<see cref="StockSource.RouteIndex"/>)? Altfel planul nu se mai citește.</summary>
    public virtual bool UsesRoute => false;

    /// <summary>Ordinea loturilor (negativ: a pleacă înaintea lui b).</summary>
    public abstract int CompareLots(LotFacts a, LotFacts b);

    /// <summary>Loturile, în ordinea în care pleacă. Ordinea e stabilă: la egalitate rămân ca în <paramref name="items"/>.</summary>
    public IEnumerable<T> OrderLots<T>(IEnumerable<T> items, Func<T, LotFacts> facts) =>
        items.OrderBy(facts, lots ??= Comparer<LotFacts>.Create(CompareLots));

    /// <summary>
    /// Locațiile de unde se ia, în ordine, pentru cantitatea cerută. Implicit: după primul lot din
    /// fiecare (în ordinea loturilor regulii), apoi după cod.
    /// </summary>
    public virtual IEnumerable<StockSource> OrderSources(IReadOnlyList<StockSource> sources, decimal need) =>
        sources.OrderBy(First, Comparer<LotFacts>.Create(CompareLots)).ThenBy(source => source.Location, StringComparer.Ordinal);

    /// <summary>Primul lot al locației, în ordinea regulii.</summary>
    protected LotFacts First(StockSource source) => OrderLots(source.Lots, lot => lot).FirstOrDefault();

    /// <summary>Ordinea FEFO: data expirării (fără dată, la urmă), apoi ora recepției, apoi lotul.</summary>
    protected static int ByExpiry(LotFacts a, LotFacts b)
    {
        var expires = (a.Expires ?? DateOnly.MaxValue).CompareTo(b.Expires ?? DateOnly.MaxValue);
        return expires != 0 ? expires : ByReceipt(a, b);
    }

    /// <summary>Ordinea FIFO: ora recepției, apoi lotul.</summary>
    protected static int ByReceipt(LotFacts a, LotFacts b)
    {
        var since = a.Since.CompareTo(b.Since);
        return since != 0 ? since : string.CompareOrdinal(a.Batch, b.Batch);
    }

    public override string ToString() => Key;
}
