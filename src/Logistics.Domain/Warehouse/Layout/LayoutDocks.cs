using Logistics.Domain.Inbound;

namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Rampele de la Sosiri sunt cele din ultima versiune publicată a configurației; fără nicio
/// versiune, cele ale configurației de pornire (<see cref="LayoutBootstrap.DockNumbers"/>). Ce e
/// doar în ciornă intră în vigoare la publicare.
/// </summary>
public sealed class LayoutDocks(ILayoutStore store) : IDocks
{
    public async Task<IReadOnlyList<int>> NumbersAsync(CancellationToken cancellationToken = default) =>
        await store.PublishedAsync(cancellationToken).ConfigureAwait(false) is { } published
            ? [.. published.Layout.Docks.Select(dock => dock.Number).Order()]
            : LayoutBootstrap.DockNumbers;
}
