namespace Tms.Warehouse;

/// <summary>Locațiile depozitului, stocul pe locații și registrul mișcărilor.</summary>
public interface IWarehouseRepository
{
    /// <summary>Toate, rafturile în ordinea codului, apoi zonele (recepție, expediere).</summary>
    Task<IReadOnlyList<Location>> LocationsAsync(CancellationToken cancellationToken = default);

    Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default);

    Task SaveLocationAsync(Location location, CancellationToken cancellationToken = default);

    /// <summary>Tot stocul, pe produs, apoi pe locație.</summary>
    Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default);

    /// <summary>Stocul dintr-o locație.</summary>
    Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>Unde e un produs, cel mai vechi stoc întâi.</summary>
    Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pune mișcarea în registru și schimbă stocul locațiilor (din From scade, în To crește;
    /// null = în afara depozitului), deodată.
    /// </summary>
    Task RecordAsync(StockMove move, CancellationToken cancellationToken = default);

    /// <summary>Intrările din recepții între from (exclusiv) și to (inclusiv), în ordinea orei.</summary>
    Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>A intrat deja în stoc produsul acesta de la avizul acesta?</summary>
    Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default);

    /// <summary>Mișcările dintr-o zi, cele mai noi întâi.</summary>
    Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default);
}
