using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Infrastructure.Data;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>
/// Configurațiile depozitului (<see cref="ILayoutStore"/>), în tabela warehouse_layouts
/// (<see cref="LayoutRow"/>): ciorna e rândul cu numărul 0, versiunile publicate au 1, 2, 3 ….
/// </summary>
internal sealed class DbLayoutStore(LogisticsDbContext context) : ILayoutStore
{
    /// <summary>Numele blocării publicării (<see cref="LogisticsDbContext.HoldAsync"/>).</summary>
    internal const string LockName = "layout";

    public async Task<LayoutDraft?> DraftAsync(CancellationToken cancellationToken = default) =>
        await context.Layouts.FirstOrDefaultAsync(row => row.Number == LayoutRow.DraftNumber, cancellationToken).ConfigureAwait(false) is { } row
            ? new LayoutDraft(Read(row), row.Revision, row.SavedAt, row.SavedBy)
            : null;

    public Task<LayoutDraft> SaveDraftAsync(WarehouseLayout layout, int revision, string savedBy, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var row = new LayoutRow
                {
                    Number = LayoutRow.DraftNumber,
                    Document = layout.ToJson(),
                    Revision = revision + 1,
                    Locations = LayoutLocations.Count(layout),
                    SavedAt = at,
                    SavedBy = savedBy,
                };
                if (revision == 0)
                {
                    // prima ciornă: dacă a făcut-o altcineva între timp, numărul 0 e deja luat
                    context.Layouts.Add(row);
                    try
                    {
                        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (DbUpdateException)
                    {
                        throw ChangedMeanwhile();
                    }
                }
                else
                {
                    var id = await context.Layouts.Where(saved => saved.Number == LayoutRow.DraftNumber).Select(saved => (long?)saved.Id)
                        .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? throw ChangedMeanwhile();
                    row.Id = id;
                    context.Layouts.Update(row).Property(saved => saved.Revision).OriginalValue = revision;
                    try
                    {
                        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        throw ChangedMeanwhile();
                    }
                }

                return new LayoutDraft(layout, row.Revision, at, savedBy);
            },
            cancellationToken);

    public async Task<LayoutVersion?> PublishedAsync(CancellationToken cancellationToken = default) =>
        Version(await context.Layouts.Where(row => row.Number > LayoutRow.DraftNumber).OrderByDescending(row => row.Number)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false));

    public async Task<LayoutVersion?> VersionAsync(int number, CancellationToken cancellationToken = default) =>
        number > LayoutRow.DraftNumber
            ? Version(await context.Layouts.FirstOrDefaultAsync(row => row.Number == number, cancellationToken).ConfigureAwait(false))
            : null;

    public async Task<IReadOnlyList<LayoutVersionInfo>> VersionsAsync(CancellationToken cancellationToken = default) =>
    [
        .. await context.Layouts
            .Where(row => row.Number > LayoutRow.DraftNumber)
            .OrderByDescending(row => row.Number)
            .Select(row => new LayoutVersionInfo(row.Number, row.SavedAt, row.SavedBy, row.Locations))
            .ToListAsync(cancellationToken).ConfigureAwait(false),
    ];

    public Task<LayoutVersion> PublishAsync(WarehouseLayout layout, int locations, string publishedBy, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.WriteAsync(
            async () =>
            {
                var last = await context.Layouts.MaxAsync(row => (int?)row.Number, cancellationToken).ConfigureAwait(false) ?? 0;
                var row = new LayoutRow
                {
                    Number = last + 1,
                    Document = layout.ToJson(),
                    Revision = 1,
                    Locations = locations,
                    SavedAt = at,
                    SavedBy = publishedBy,
                };
                context.Layouts.Add(row);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return new LayoutVersion(row.Number, layout, at, publishedBy, locations);
            },
            cancellationToken);

    public Task HoldAsync(CancellationToken cancellationToken = default) => context.HoldAsync([LockName], cancellationToken);

    private static WarehouseLayout Read(LayoutRow row) => DocumentJson.Read<WarehouseLayout>(row.Document);

    private static LayoutVersion? Version(LayoutRow? row) =>
        row is null ? null : new LayoutVersion(row.Number, Read(row), row.SavedAt, row.SavedBy, row.Locations);

    private static ConcurrentChangeException ChangedMeanwhile() =>
        new("Configurația a fost salvată între timp de altcineva: încarcă din nou pagina.");
}
