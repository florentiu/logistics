namespace Tms.Fleet;

/// <summary>Mașinile flotei proprii. Implementările dau rândurile prin <see cref="Vehicle.FromRow"/>.</summary>
public interface IFleetRepository
{
    /// <summary>În ordinea din flotă.</summary>
    Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default);
}
