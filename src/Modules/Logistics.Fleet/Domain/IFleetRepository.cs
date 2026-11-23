namespace Logistics.Fleet.Domain;

/// <summary>Mașinile flotei proprii.</summary>
public interface IFleetRepository
{
    /// <summary>În ordinea din flotă.</summary>
    Task<IReadOnlyList<Vehicle>> AllAsync(CancellationToken cancellationToken = default);
}
