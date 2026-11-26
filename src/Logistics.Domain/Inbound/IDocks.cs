namespace Logistics.Domain.Inbound;

/// <summary>
/// Rampele depozitului. Nu le stabilesc Sosirile, ci configurația depozitului
/// (<c>Warehouse/Layout/LayoutDocks</c>, din versiunea publicată).
/// </summary>
public interface IDocks
{
    /// <summary>Numerele rampelor, crescător.</summary>
    Task<IReadOnlyList<int>> NumbersAsync(CancellationToken cancellationToken = default);
}
