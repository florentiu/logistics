using System.Text.Json.Nodes;
using FluentValidation.Results;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Configurația depozitului: ciorna în lucru, previzualizarea, publicarea (care face și scoate
/// locațiile de raft) și versiunile publicate.
/// </summary>
/// <remarks>
/// <para>
/// Ciorna se salvează cât de des vrea editorul, dacă structura e bună (<see cref="LayoutValidator"/>,
/// regulile implicite); așezarea (suprapuneri, culoare, stâlpi) se cere abia la publicare. Ciorna
/// are o revizie: o salvare peste o revizie veche (două ferestre, doi oameni) e refuzată cu
/// <see cref="ConcurrentChangeException"/>.
/// </para>
/// <para>
/// Publicarea e o unitate de lucru: locațiile noi, cele scoase, versiunea și istoricul se salvează
/// împreună sau deloc. Ține pe loc configurația (o publicare odată) și locațiile care pleacă (nicio
/// depozitare nu intră în ele cât se verifică), apoi refuză dacă vreuna are marfă.
/// </para>
/// </remarks>
public sealed class LayoutService(
    ILayoutStore store,
    IWarehouseRepository warehouse,
    LayoutValidator validator,
    InboundRules inbound,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>
    /// Ciorna de lucru: cea salvată sau, fără ea, o copie a versiunii publicate, iar fără nicio
    /// versiune, configurația de pornire din locațiile de acum (<see cref="LayoutBootstrap"/>).
    /// Una nesalvată are revizia 0.
    /// </summary>
    public async Task<LayoutDraft> DraftAsync(CancellationToken cancellationToken = default)
    {
        if (await store.DraftAsync(cancellationToken).ConfigureAwait(false) is { } draft)
        {
            return draft;
        }
        var published = await store.PublishedAsync(cancellationToken).ConfigureAwait(false);

        return new LayoutDraft(published?.Layout ?? await BootstrapAsync(cancellationToken).ConfigureAwait(false), 0, null, "");
    }

    /// <summary>După ce se desenează depozitul azi: ultima versiune publicată sau, fără ea, configurația de pornire.</summary>
    public async Task<WarehouseLayout> CurrentAsync(CancellationToken cancellationToken = default) =>
        (await store.PublishedAsync(cancellationToken).ConfigureAwait(false))?.Layout ?? await BootstrapAsync(cancellationToken).ConfigureAwait(false);

    public Task<LayoutVersion?> PublishedAsync(CancellationToken cancellationToken = default) => store.PublishedAsync(cancellationToken);

    public Task<LayoutVersion?> VersionAsync(int number, CancellationToken cancellationToken = default) => store.VersionAsync(number, cancellationToken);

    public Task<IReadOnlyList<LayoutVersionInfo>> VersionsAsync(CancellationToken cancellationToken = default) => store.VersionsAsync(cancellationToken);

    /// <summary>
    /// Salvează ciorna peste revizia citită de pagină. Întoarce ciorna salvată și ce ar opri încă
    /// publicarea (așezarea).
    /// </summary>
    /// <exception cref="InvalidLayoutException">Structura nu e bună: nu se salvează nimic.</exception>
    /// <exception cref="ConcurrentChangeException">Ciorna s-a salvat între timp de altcineva.</exception>
    public async Task<(LayoutDraft Draft, IReadOnlyList<LayoutIssue> Issues)> SaveDraftAsync(WarehouseLayout layout, int revision, CancellationToken cancellationToken = default)
    {
        var structure = await validator.ValidateAsync(layout, cancellationToken).ConfigureAwait(false);
        if (!structure.IsValid)
        {
            throw Invalid("Ciorna nu s-a salvat", structure);
        }
        var draft = await store.SaveDraftAsync(layout, revision, user.Actor.Name, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);

        return (draft, await IssuesAsync(layout, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Ce ar face publicarea documentului dat, fără să schimbe ceva: ce o oprește și cum se schimbă locațiile.</summary>
    public async Task<LayoutPreview> PreviewAsync(WarehouseLayout layout, CancellationToken cancellationToken = default)
    {
        var issues = await IssuesAsync(layout, cancellationToken).ConfigureAwait(false);
        if (issues.Count > 0 && !(await validator.ValidateAsync(layout, cancellationToken).ConfigureAwait(false)).IsValid)
        {
            // fără o structură bună, locațiile nu se pot face
            return new LayoutPreview(issues, new LayoutChange([], [], [], 0));
        }
        var change = LayoutLocations.Change(
            layout,
            await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false),
            await warehouse.StockAsync(cancellationToken).ConfigureAwait(false));

        return new LayoutPreview(issues, change);
    }

    /// <summary>
    /// Publică ciorna, la revizia văzută de pagină: face locațiile noi, le scoate pe cele care nu
    /// mai sunt în configurație (doar goale), pune recepția și expedierea dacă lipsesc, salvează
    /// versiunea următoare și o trece în istoric. Locațiile care rămân își păstrează blocarea.
    /// </summary>
    /// <exception cref="InvalidLayoutException">
    /// Nu e ciornă, configurația încalcă o regulă sau o locație scoasă are marfă (<see cref="InvalidLayoutException.InUse"/>).
    /// </exception>
    /// <exception cref="ConcurrentChangeException">Ciorna s-a schimbat după ce a văzut-o pagina.</exception>
    public Task<LayoutVersion> PublishAsync(int revision, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await store.HoldAsync(cancellationToken).ConfigureAwait(false);
                var draft = await store.DraftAsync(cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidLayoutException("Salvează întâi configurația: nu e nicio ciornă de publicat.");
                if (draft.Revision != revision)
                {
                    throw new ConcurrentChangeException("Configurația s-a schimbat între timp: încarcă din nou pagina.");
                }
                var result = await validator.ForPublishAsync(draft.Layout, cancellationToken).ConfigureAwait(false);
                if (!result.IsValid)
                {
                    throw Invalid("Configurația nu s-a publicat", result);
                }

                // locațiile se schimbă doar la publicare, iar publicarea e ținută pe loc: lista rămâne aceeași
                var current = await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false);
                var leaving = LayoutLocations.Change(draft.Layout, current, []).Removed.Select(location => location.Code).ToList();
                await warehouse.LockLocationsAsync(leaving, cancellationToken).ConfigureAwait(false);
                var change = LayoutLocations.Change(draft.Layout, current, await warehouse.StockAsync(cancellationToken).ConfigureAwait(false));
                var counting = change.Removed.Where(Counts.StockCount.Holds).Select(location => location.Code).ToList();
                if (counting.Count > 0)
                {
                    throw new InvalidLayoutException($"Configurația nu s-a publicat: rafturile scoase {string.Join(", ", counting.Take(5))} sunt la inventar. Închide sau anulează întâi inventarul.");
                }
                if (change.InUse.Count > 0)
                {
                    var codes = string.Join(", ", change.InUse.Take(5).Select(location => location.Code));
                    var more = change.InUse.Count > 5 ? $" și încă {change.InUse.Count - 5}" : "";
                    throw new InvalidLayoutException(
                        $"Configurația nu s-a publicat: locațiile scoase {codes}{more} au încă marfă. Mut-o întâi pe alte rafturi.",
                        [],
                        change.InUse);
                }

                await warehouse.AddLocationsAsync(change.Added, cancellationToken).ConfigureAwait(false);
                await warehouse.RemoveLocationsAsync(leaving, cancellationToken).ConfigureAwait(false);
                foreach (var area in new[] { Location.Receiving(), Location.Dispatch() })
                {
                    if (!current.Any(location => location.Code == area.Code))
                    {
                        await warehouse.SaveLocationAsync(area, cancellationToken).ConfigureAwait(false);
                    }
                }

                var version = await store.PublishAsync(draft.Layout, LayoutLocations.Count(draft.Layout), user.Actor.Name, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.LayoutPublished, $"v{version.Number}", new JsonObject
                {
                    ["version"] = version.Number,
                    ["locations"] = version.Locations,
                    ["added"] = change.Added.Count,
                    ["removed"] = change.Removed.Count,
                }, cancellationToken).ConfigureAwait(false);

                return version;
            },
            cancellationToken);

    /// <summary>Pune o versiune publicată în ciornă (peste revizia citită), ca să se poată publica din nou.</summary>
    /// <exception cref="InvalidLayoutException">Nu e versiunea cerută.</exception>
    public async Task<LayoutDraft> RestoreAsync(int number, int revision, CancellationToken cancellationToken = default)
    {
        var version = await store.VersionAsync(number, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidLayoutException($"Nu există versiunea {number}.");

        return (await SaveDraftAsync(version.Layout, revision, cancellationToken).ConfigureAwait(false)).Draft;
    }

    private async Task<WarehouseLayout> BootstrapAsync(CancellationToken cancellationToken) =>
        LayoutBootstrap.From(await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false), inbound.DockNumbers);

    private async Task<IReadOnlyList<LayoutIssue>> IssuesAsync(WarehouseLayout layout, CancellationToken cancellationToken) =>
        Issues(await validator.ForPublishAsync(layout, cancellationToken).ConfigureAwait(false));

    private static List<LayoutIssue> Issues(ValidationResult result) =>
        [.. result.Errors.Select(error => new LayoutIssue(error.PropertyName, error.ErrorMessage))];

    private static InvalidLayoutException Invalid(string what, ValidationResult result) =>
        new($"{what}: {result.Errors[0].ErrorMessage}", Issues(result));
}

/// <summary>Ce ar face publicarea: ce o oprește (regulile încălcate, locațiile scoase cu marfă) și cum se schimbă locațiile.</summary>
public sealed record LayoutPreview(IReadOnlyList<LayoutIssue> Issues, LayoutChange Change)
{
    public bool CanPublish => Issues.Count == 0 && Change.InUse.Count == 0;
}
