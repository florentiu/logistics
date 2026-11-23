namespace Logistics.Domain.Inbound;

/// <summary>Sosirile (avizele) și liniile lor.</summary>
public interface IArrivalRepository
{
    Task<Arrival?> FindAsync(int id, CancellationToken cancellationToken = default);

    Task<Arrival?> FindByNumberAsync(string number, CancellationToken cancellationToken = default);

    /// <summary>Sosirile așteptate în ziua dată, în ordinea orei.</summary>
    Task<IReadOnlyList<Arrival>> OfDayAsync(DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>Cine se descarcă acum la rampa dată (null = liberă).</summary>
    Task<Arrival?> UnloadingAtAsync(int dock, CancellationToken cancellationToken = default);

    /// <summary>Sosirile care se descarcă acum, la orice rampă, în ordinea rampelor.</summary>
    Task<IReadOnlyList<Arrival>> UnloadingAsync(CancellationToken cancellationToken = default);

    /// <summary>Sosirile recepționate cu diferențe încă nelămurite, cele mai vechi întâi.</summary>
    Task<IReadOnlyList<Arrival>> WithOpenIssuesAsync(CancellationToken cancellationToken = default);

    /// <summary>Salvează și o întoarce cu id (una nouă îl primește acum).</summary>
    Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken = default);
}
