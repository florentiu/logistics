using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse.Counts;

/// <summary>
/// Inventarul rafturilor: pornirea (ce era pe fiecare raft, rafturile blocate), numărarea raft cu
/// raft, închiderea (diferențele intră în stoc ca ajustări, rafturile se deblochează) și anularea.
/// </summary>
/// <remarks>
/// <para>
/// Cât se numără, rafturile sunt blocate cu motivul inventarului (<see cref="StockCount.BlockReason"/>):
/// nu se depozitează și nu se culege de pe ele, nu se mută marfă pe ele sau de pe ele, iar blocarea
/// nu se schimbă de mână. Un raft cu marfă promisă unei liste de culegere nu intră în inventar: lista
/// s-ar culege din el cât se numără. Așa, la închidere, stocul rafturilor e cel de la pornire, iar
/// ce s-a numărat se compară cu el.
/// </para>
/// <para>
/// Fiecare pas e o unitate de lucru. Pornirea ține pe loc stocul produselor de pe rafturi și
/// rafturile (în ordinea depozitării: întâi produsele, apoi rafturile); numărarea și închiderea
/// țin pe loc inventarul, deci o numărare nu intră după închidere.
/// </para>
/// </remarks>
public sealed class StockCountService(
    IStockCountRepository counts,
    IWarehouseRepository warehouse,
    IPickRepository picks,
    WarehouseService stock,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>Cel mult atâtea rafturi într-un inventar.</summary>
    public const int MaxLocations = 5000;

    public Task<StockCount?> FindAsync(int id, CancellationToken cancellationToken = default) => counts.FindAsync(id, cancellationToken);

    public Task<IReadOnlyList<StockCount>> OpenAsync(CancellationToken cancellationToken = default) => counts.OpenAsync(cancellationToken);

    public Task<IReadOnlyList<StockCount>> RecentAsync(int take = 10, CancellationToken cancellationToken = default) => counts.RecentAsync(take, cancellationToken);

    /// <summary>
    /// Pornește inventarul rafturilor date: notează ce e pe fiecare și le blochează. Rafturile în
    /// ordinea drumului de culegere (configurația publicată), ca numărătoarea să meargă la fel.
    /// </summary>
    /// <exception cref="InvalidStockMoveException">
    /// Niciun raft, unul care nu există sau nu e raft, unul la alt inventar sau unul cu marfă promisă listelor de culegere.
    /// </exception>
    public Task<StockCount> StartAsync(IReadOnlyCollection<string> codes, bool blind, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var wanted = codes.Select(code => code.Trim().ToUpperInvariant()).Where(code => code.Length > 0).ToHashSet(StringComparer.Ordinal);
                if (wanted.Count == 0)
                {
                    throw new InvalidStockMoveException("Alege rafturile de numărat.");
                }
                if (wanted.Count > MaxLocations)
                {
                    throw new InvalidStockMoveException($"Cel mult {RomanianFormat.Count(MaxLocations)} de rafturi într-un inventar: împarte-l pe rânduri.");
                }

                // întâi produsele de pe rafturi, apoi rafturile (ordinea depozitării: nimeni nu așteaptă în cerc)
                var before = Products(await warehouse.StockAsync(cancellationToken).ConfigureAwait(false), wanted);
                await warehouse.LockAsync(before, cancellationToken).ConfigureAwait(false);
                await warehouse.LockLocationsAsync(wanted, cancellationToken).ConfigureAwait(false);
                var onRacks = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).Where(item => wanted.Contains(item.Location)).ToList();
                if (onRacks.Any(item => !before.Contains(item.ProductCode)))
                {
                    throw new ConcurrentChangeException("Marfa de pe rafturi s-a schimbat între timp: pornește inventarul din nou.");
                }

                var locations = (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Where(l => wanted.Contains(l.Code)).ToDictionary(l => l.Code, StringComparer.Ordinal);
                Refuse(wanted.Where(code => !locations.ContainsKey(code)), "Nu există locația", "Nu există locațiile");
                Refuse(locations.Values.Where(l => !l.IsRack).Select(l => l.Code), "Se numără doar rafturile, nu", "Se numără doar rafturile, nu");
                Refuse(locations.Values.Where(StockCount.Holds).Select(l => l.Code), "E deja la inventar raftul", "Sunt deja la inventar rafturile");
                var promised = (await picks.ReservedAsync(cancellationToken).ConfigureAwait(false)).Keys.Select(key => key.Location).Where(wanted.Contains).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
                if (promised.Count > 0)
                {
                    throw new InvalidStockMoveException(
                        $"Pe {(promised.Count == 1 ? "raftul" : "rafturile")} {List(promised)} e marfă promisă listelor de culegere: culege-o întâi sau lasă {(promised.Count == 1 ? "raftul" : "rafturile")} în afara inventarului.");
                }

                var plan = await stock.PlanAsync(cancellationToken).ConfigureAwait(false);
                var items = onRacks.ToLookup(item => item.Location, StringComparer.Ordinal);
                var started = await counts.AddAsync(
                    new StockCount(
                        null,
                        CountStatus.Open,
                        blind,
                        clock.GetLocalNow(),
                        user.Actor.Name,
                        [
                            .. plan.InRoute(wanted).Select(code => new CountLocation(
                                code,
                                locations[code].BlockedReason,
                                [.. items[code].OrderBy(i => i.ProductCode, StringComparer.Ordinal).Select(i => new CountLine(i.ProductCode, i.ProductName, i.Unit, i.Quantity))])),
                        ]),
                    cancellationToken).ConfigureAwait(false);
                foreach (var location in locations.Values)
                {
                    await warehouse.SaveLocationAsync(location with { BlockedReason = started.BlockReason }, cancellationToken).ConfigureAwait(false);
                }
                await history.RecordAsync(HistoryAction.CountStarted, started.Number, new JsonObject { ["locations"] = wanted.Count, ["blind"] = blind }, cancellationToken).ConfigureAwait(false);

                return started;
            },
            cancellationToken);

    /// <summary>
    /// Ce s-a găsit într-un raft: câte din fiecare produs (cele de la pornire care lipsesc din listă
    /// nu s-au găsit: zero), plus produsele găsite în plus. Se poate număra din nou, cât e deschis.
    /// </summary>
    public Task<StockCount> CountAsync(int id, string code, IReadOnlyList<CountedProduct> found, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await counts.HoldAsync(id, cancellationToken).ConfigureAwait(false);
                var count = await OpenCountAsync(id, cancellationToken).ConfigureAwait(false);
                var rack = code.Trim().ToUpperInvariant();
                var location = count.Location(rack) ?? throw new InvalidStockMoveException($"Raftul {rack} nu e în inventarul {count.Number}.");
                if (found.GroupBy(p => p.ProductCode.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                {
                    throw new InvalidStockMoveException("Un produs apare de două ori: scrie-l o singură dată, cu tot ce ai găsit.");
                }
                foreach (var product in found)
                {
                    if (product.ProductCode.Trim().Length == 0)
                    {
                        throw new InvalidStockMoveException("Scrie codul produsului găsit.");
                    }
                    if (product.Quantity < 0 || !Quantities.IsExact(product.Quantity))
                    {
                        throw new InvalidStockMoveException($"Cantitatea e un număr pozitiv, cu cel mult {Quantities.Decimals} zecimale.");
                    }
                }

                var counted = found.ToDictionary(p => p.ProductCode.Trim().ToUpperInvariant(), StringComparer.Ordinal);
                List<CountLine> lines = [.. location.Lines.Select(line => line with { Counted = counted.TryGetValue(line.ProductCode.ToUpperInvariant(), out var p) ? p.Quantity : 0 })];
                var known = location.Lines.Select(line => line.ProductCode.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
                foreach (var extra in counted.Where(pair => !known.Contains(pair.Key)).Select(pair => pair.Value))
                {
                    // codul, numele și unitatea: cele știute din stoc (codul scris așa cum e sau cu
                    // majuscule), altfel cele scrise
                    var typed = extra.ProductCode.Trim();
                    var elsewhere = await StockedAsync(typed, cancellationToken).ConfigureAwait(false)
                        ?? await StockedAsync(typed.ToUpperInvariant(), cancellationToken).ConfigureAwait(false);
                    lines.Add(new CountLine(
                        elsewhere?.ProductCode ?? typed.ToUpperInvariant(),
                        elsewhere?.ProductName ?? (string.IsNullOrWhiteSpace(extra.Name) ? typed.ToUpperInvariant() : extra.Name.Trim()),
                        elsewhere?.Unit ?? (string.IsNullOrWhiteSpace(extra.Unit) ? "BUC" : extra.Unit.Trim().ToUpperInvariant()),
                        0,
                        extra.Quantity));
                }
                var updated = location with { Lines = lines, CountedAt = clock.GetLocalNow(), CountedBy = user.Actor.Name };
                await counts.SaveLocationAsync(id, updated, cancellationToken).ConfigureAwait(false);

                return count with { Locations = [.. count.Locations.Select(l => l.Code == rack ? updated : l)] };
            },
            cancellationToken);

    /// <summary>
    /// Închide inventarul: pentru fiecare produs din fiecare raft, diferența dintre ce s-a numărat și
    /// ce e pe raft intră în stoc (o ajustare în plus sau în minus, cu numărul inventarului), apoi
    /// rafturile se deblochează (cele blocate dinainte rămân blocate, cu motivul lor).
    /// </summary>
    /// <exception cref="InvalidStockMoveException">Inventarul nu e deschis sau mai sunt rafturi nenumărate.</exception>
    public Task<StockCount> CloseAsync(int id, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await counts.HoldAsync(id, cancellationToken).ConfigureAwait(false);
                var count = await OpenCountAsync(id, cancellationToken).ConfigureAwait(false);
                var left = count.Locations.Where(l => !l.IsCounted).Select(l => l.Code).ToList();
                if (left.Count > 0)
                {
                    throw new InvalidStockMoveException($"Mai {(left.Count == 1 ? "e de numărat raftul" : $"sunt de numărat {left.Count} rafturi:")} {List(left)}.");
                }

                var codes = count.Locations.Select(l => l.Code).ToHashSet(StringComparer.Ordinal);
                var products = Products(await warehouse.StockAsync(cancellationToken).ConfigureAwait(false), codes);
                products.UnionWith(count.Locations.SelectMany(l => l.Lines).Select(line => line.ProductCode));
                await warehouse.LockAsync(products, cancellationToken).ConfigureAwait(false);
                await warehouse.LockLocationsAsync(codes, cancellationToken).ConfigureAwait(false);
                var now = clock.GetLocalNow();
                var current = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).Where(item => codes.Contains(item.Location)).ToLookup(item => item.Location, StringComparer.Ordinal);

                var adjusted = 0;
                foreach (var location in count.Locations)
                {
                    var here = current[location.Code].ToDictionary(item => item.ProductCode, StringComparer.Ordinal);
                    var lines = location.Lines.ToDictionary(line => line.ProductCode, StringComparer.Ordinal);
                    foreach (var product in here.Keys.Union(lines.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
                    {
                        // un produs de pe raft care nu e în listă nu s-a găsit
                        var counted = lines.TryGetValue(product, out var line) ? line.Counted ?? 0 : 0;
                        var onShelf = here.TryGetValue(product, out var item) ? item.Quantity : 0;
                        var difference = counted - onShelf;
                        if (difference == 0)
                        {
                            continue;
                        }
                        var (name, unit) = item is not null ? (item.ProductName, item.Unit) : (line!.ProductName, line.Unit);
                        await warehouse.RecordAsync(new StockMove(
                            now, MoveKind.Adjust, product, name, unit, Math.Abs(difference),
                            difference < 0 ? location.Code : null,
                            difference > 0 ? location.Code : null,
                            count.Number, user.Actor.Name), cancellationToken).ConfigureAwait(false);
                        adjusted++;
                    }
                }

                await ReleaseAsync(count, cancellationToken).ConfigureAwait(false);
                await counts.SaveStatusAsync(id, CountStatus.Closed, now, user.Actor.Name, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.CountClosed, count.Number, new JsonObject
                {
                    ["locations"] = count.Locations.Count,
                    ["adjusted"] = adjusted,
                }, cancellationToken).ConfigureAwait(false);

                return count with { Status = CountStatus.Closed, ClosedAt = now, ClosedBy = user.Actor.Name };
            },
            cancellationToken);

    /// <summary>Anulează inventarul: stocul rămâne cum e, rafturile se deblochează.</summary>
    public Task<StockCount> CancelAsync(int id, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await counts.HoldAsync(id, cancellationToken).ConfigureAwait(false);
                var count = await OpenCountAsync(id, cancellationToken).ConfigureAwait(false);
                await warehouse.LockLocationsAsync([.. count.Locations.Select(l => l.Code)], cancellationToken).ConfigureAwait(false);
                var now = clock.GetLocalNow();
                await ReleaseAsync(count, cancellationToken).ConfigureAwait(false);
                await counts.SaveStatusAsync(id, CountStatus.Cancelled, now, user.Actor.Name, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.CountCancelled, count.Number, new JsonObject { ["locations"] = count.Locations.Count }, cancellationToken).ConfigureAwait(false);

                return count with { Status = CountStatus.Cancelled, ClosedAt = now, ClosedBy = user.Actor.Name };
            },
            cancellationToken);

    /// <summary>Rafturile inventarului, deblocate: cu motivul de dinainte, dacă aveau unul.</summary>
    private async Task ReleaseAsync(StockCount count, CancellationToken cancellationToken)
    {
        foreach (var counted in count.Locations)
        {
            if (await warehouse.LocationAsync(counted.Code, cancellationToken).ConfigureAwait(false) is { } location && location.BlockedReason == count.BlockReason)
            {
                await warehouse.SaveLocationAsync(location with { BlockedReason = counted.PreviousBlock }, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    // un rând de stoc al produsului, oriunde (pentru codul, numele și unitatea lui)
    private async Task<StockItem?> StockedAsync(string productCode, CancellationToken cancellationToken) =>
        await warehouse.StockOfAsync(productCode, cancellationToken).ConfigureAwait(false) is [var first, ..] ? first : null;

    private async Task<StockCount> OpenCountAsync(int id, CancellationToken cancellationToken)
    {
        var count = await counts.FindAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidStockMoveException("Nu există inventarul.");
        if (count.Status != CountStatus.Open)
        {
            throw new InvalidStockMoveException($"Inventarul {count.Number} e {count.Status.Title.ToLowerInvariant()}: nu se mai schimbă.");
        }

        return count;
    }

    private static HashSet<string> Products(IEnumerable<StockItem> items, HashSet<string> locations) =>
        items.Where(item => locations.Contains(item.Location)).Select(item => item.ProductCode).ToHashSet(StringComparer.Ordinal);

    private static string List(List<string> codes) =>
        string.Join(", ", codes.Take(8)) + (codes.Count > 8 ? $" și încă {codes.Count - 8}" : "");

    private static void Refuse(IEnumerable<string> codes, string one, string many)
    {
        var list = codes.Order(StringComparer.Ordinal).ToList();
        if (list.Count > 0)
        {
            throw new InvalidStockMoveException($"{(list.Count == 1 ? one : many)} {List(list)}.");
        }
    }
}

/// <summary>Un produs găsit într-un raft: codul, câte bucăți și, pentru unul neștiut, numele și unitatea.</summary>
public sealed record CountedProduct(string ProductCode, decimal Quantity, string? Name = null, string? Unit = null);
