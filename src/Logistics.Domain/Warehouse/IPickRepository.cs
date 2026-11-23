namespace Logistics.Domain.Warehouse;

/// <summary>Listele de culegere ale comenzilor.</summary>
public interface IPickRepository
{
    Task<Pick?> FindAsync(int id, CancellationToken cancellationToken = default);

    Task<Pick?> ForOrderAsync(string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>Listele comenzilor date, după numărul comenzii (cele fără listă lipsesc).</summary>
    Task<IReadOnlyDictionary<string, Pick>> ForOrdersAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default);

    /// <summary>
    /// Listele într-o stare, în ordinea în care au ajuns în ea: de cules după când s-au făcut,
    /// la expediere după când s-au cules, încărcate după când s-au încărcat.
    /// </summary>
    Task<IReadOnlyList<Pick>> WithStatusAsync(PickStatus status, CancellationToken cancellationToken = default);

    /// <summary>Ce e promis listelor încă de cules, pe raft și produs: nu se mai dă altei comenzi.</summary>
    Task<IReadOnlyDictionary<(string Location, string Sku), decimal>> ReservedAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Salvează și o întoarce cu id (una nouă îl primește acum) și cu versiunea următoare.
    /// </summary>
    /// <exception cref="Shared.ConcurrentChangeException">
    /// Lista din bază nu mai e la versiunea <see cref="Pick.Version"/>: altcineva a salvat-o între
    /// timp. Nu se salvează nimic.
    /// </exception>
    Task<Pick> SaveAsync(Pick pick, CancellationToken cancellationToken = default);
}
