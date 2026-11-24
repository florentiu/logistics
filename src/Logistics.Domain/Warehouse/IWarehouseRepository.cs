namespace Logistics.Domain.Warehouse;

/// <summary>Locațiile depozitului, stocul pe locații și registrul mișcărilor.</summary>
public interface IWarehouseRepository
{
    /// <summary>Toate, rafturile în ordinea codului, apoi zonele (recepție, expediere).</summary>
    Task<IReadOnlyList<Location>> LocationsAsync(CancellationToken cancellationToken = default);

    Task<Location?> LocationAsync(string code, CancellationToken cancellationToken = default);

    Task SaveLocationAsync(Location location, CancellationToken cancellationToken = default);

    /// <summary>Adaugă locații noi, toate deodată (publicarea configurației).</summary>
    Task AddLocationsAsync(IReadOnlyList<Location> locations, CancellationToken cancellationToken = default);

    /// <summary>Scoate locațiile date (publicarea configurației le scoate doar goale).</summary>
    Task RemoveLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);

    /// <summary>Tot stocul, pe produs, apoi pe locație.</summary>
    Task<IReadOnlyList<StockItem>> StockAsync(CancellationToken cancellationToken = default);

    /// <summary>Stocul dintr-o locație.</summary>
    Task<IReadOnlyList<StockItem>> StockAtAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unde e un produs, locația cu marfa cea mai veche întâi (după <see cref="StockItem.Since"/>,
    /// ora recepției): de acolo se culege întâi.
    /// </summary>
    Task<IReadOnlyList<StockItem>> StockOfAsync(string productCode, CancellationToken cancellationToken = default);

    /// <summary>Toate loturile, pe produs, locație și ordinea FEFO.</summary>
    Task<IReadOnlyList<StockLot>> LotsAsync(CancellationToken cancellationToken = default);

    /// <summary>Loturile unui produs, în ordinea în care pleacă (FEFO: ce expiră întâi, apoi cea mai veche marfă).</summary>
    Task<IReadOnlyList<StockLot>> LotsOfAsync(string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pune mișcarea în registru și schimbă stocul locațiilor (din From scade, în To crește;
    /// null = în afara depozitului), deodată. Din From pleacă întâi ce expiră mai repede, apoi
    /// marfa cea mai veche (FEFO; o mișcare cu lot, doar din lotul ei; cu FreshOn, doar marfă
    /// neexpirată), iar în To ajunge cu lotul și ora ei de recepție; o recepție (From null) aduce
    /// marfă cu ora mișcării și lotul mișcării. În registru rămâne câte un rând pe lot.
    /// </summary>
    /// <exception cref="InvalidStockMoveException">
    /// În From nu e cât se scoate: stocul nu iese niciodată negativ. Nu se schimbă nimic.
    /// </exception>
    Task RecordAsync(StockMove move, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ține pe loc stocul produselor date până la sfârșitul unității de lucru
    /// (<see cref="Shared.IUnitOfWork"/>): alt caz de utilizare care le mută sau le alocă
    /// așteaptă. Așa ce verifică serviciul (cât e pe raft, cât e promis altor liste) rămâne
    /// adevărat până salvează.
    /// </summary>
    /// <remarks>
    /// Se cere la începutul unității, o dată, cu toate produsele ei: blocările se iau mereu în
    /// aceeași ordine, deci două unități nu se pot aștepta una pe alta.
    /// </remarks>
    /// <exception cref="InvalidOperationException">În afara unei unități de lucru, unde n-ar ține nimic.</exception>
    Task LockAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ține pe loc locațiile date până la sfârșitul unității de lucru: o depozitare pe ele și
    /// publicarea unei configurații care le scoate nu se fac deodată. Se cere o dată, după stocul
    /// produselor (<see cref="LockAsync"/>), dacă e cazul.
    /// </summary>
    /// <exception cref="InvalidOperationException">În afara unei unități de lucru, unde n-ar ține nimic.</exception>
    Task LockLocationsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);

    /// <summary>Intrările din recepții între from (exclusiv) și to (inclusiv), în ordinea orei.</summary>
    Task<IReadOnlyList<StockMove>> ReceiptsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>A intrat deja în stoc produsul acesta de la avizul acesta?</summary>
    Task<bool> HasReceiptAsync(string reference, string productCode, CancellationToken cancellationToken = default);

    /// <summary>De câte ori s-a cules din fiecare locație între from și to (inclusiv amândouă): cât de folosit e fiecare raft.</summary>
    Task<IReadOnlyDictionary<string, int>> PicksFromAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>Mișcările dintr-o zi, cele mai noi întâi.</summary>
    Task<IReadOnlyList<StockMove>> MovesOnAsync(DateOnly day, CancellationToken cancellationToken = default);
}
