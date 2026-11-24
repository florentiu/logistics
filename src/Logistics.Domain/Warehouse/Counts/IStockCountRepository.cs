namespace Logistics.Domain.Warehouse.Counts;

/// <summary>Inventarele: rafturile lor, ce era pe ele și ce s-a numărat.</summary>
public interface IStockCountRepository
{
    Task<StockCount?> FindAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Cele care se numără acum, cel mai vechi întâi.</summary>
    Task<IReadOnlyList<StockCount>> OpenAsync(CancellationToken cancellationToken = default);

    /// <summary>Ultimele închise sau anulate, cel mai nou întâi.</summary>
    Task<IReadOnlyList<StockCount>> RecentAsync(int take, CancellationToken cancellationToken = default);

    /// <summary>Salvează un inventar nou și îl întoarce cu id.</summary>
    Task<StockCount> AddAsync(StockCount count, CancellationToken cancellationToken = default);

    /// <summary>Ce s-a numărat într-un raft: produsele lui, cine și când.</summary>
    Task SaveLocationAsync(int id, CountLocation location, CancellationToken cancellationToken = default);

    /// <summary>Închis sau anulat: când și de cine.</summary>
    Task SaveStatusAsync(int id, CountStatus status, DateTimeOffset at, string by, CancellationToken cancellationToken = default);

    /// <summary>Ține pe loc inventarul până la sfârșitul unității de lucru: o numărare și închiderea lui nu se fac deodată.</summary>
    Task HoldAsync(int id, CancellationToken cancellationToken = default);
}
