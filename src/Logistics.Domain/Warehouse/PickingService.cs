using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Culegerea comenzilor din depozit.
/// </summary>
/// <remarks>
/// Lista unei comenzi ia fiecare produs de pe rafturile unde e (în ordinea regulii lui de rotație,
/// <see cref="RotationPolicy"/>: implicit FEFO; fără rafturile blocate și fără ce e promis deja
/// altor liste); ce nu ajunge rămâne „lipsă stoc”,
/// până când marfa intră și lista se completează (refill). Culegerea mută marfa de pe raft în
/// zona de expediere, încărcarea o scoate din depozit. Totul prin registrul de stoc;
/// culegerea, completarea și încărcarea, și în istoric.
/// <para>
/// Fiecare pas al unei liste e o unitate de lucru (<see cref="IUnitOfWork"/>): mișcările de
/// stoc, lista și istoricul se salvează împreună sau deloc. Pașii pe toate listele deodată
/// (<see cref="PrepareAllAsync"/>, <see cref="RefillAllAsync"/>) sunt câte o unitate pe listă:
/// una care nu se poate face nu le oprește pe celelalte. Încărcarea unei mașini
/// (<see cref="LoadAsync(IReadOnlyCollection{int}, CancellationToken)"/>) e o singură unitate:
/// marfa nu pleacă doar pentru o parte din comenzi.
/// </para>
/// <para>
/// Mai mulți oameni lucrează deodată: fiecare pas ține pe loc stocul produselor lui
/// (<see cref="IWarehouseRepository.LockAsync"/>), deci ce verifică (cât e pe raft, cât e
/// promis altor liste) rămâne adevărat până salvează. Două liste făcute deodată nu primesc
/// aceeași marfă. Un pas pe o listă pe care altcineva a schimbat-o între timp (versiunea
/// listei) e refuzat cu <see cref="ConcurrentChangeException"/>, fără să mute nimic.
/// </para>
/// </remarks>
public sealed class PickingService(
    IWarehouseRepository warehouse,
    IPickRepository picks,
    IOrderRepository orders,
    RotationPolicy rotation,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>Din câte zile în urmă se caută comenzile fără listă.</summary>
    public const int HorizonDays = 2;

    /// <summary>Comenzile recente cu produse de cules și fără listă, cele mai vechi întâi.</summary>
    public async Task<IReadOnlyList<Order>> PendingAsync(CancellationToken cancellationToken = default)
    {
        var since = clock.GetLocalNow().DateTime.Date.AddDays(-HorizonDays);
        var recent = (await orders.BetweenAsync(since, null, cancellationToken).ConfigureAwait(false)).Where(o => o.Products().Count > 0).ToList();
        var done = await picks.ForOrdersAsync([.. recent.Select(o => o.Number)], cancellationToken).ConfigureAwait(false);

        return [.. recent.Where(o => !done.ContainsKey(o.Number))];
    }

    /// <summary>Lista de culegere a unei comenzi, cu rafturile alese acum.</summary>
    public Task<Pick> PrepareAsync(Order order, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                // întâi stocul pe loc: ce e deja listat și ce e promis se citesc abia după
                await LockAsync(order.Products().Select(p => p.Sku), cancellationToken).ConfigureAwait(false);
                if (await picks.ForOrderAsync(order.Number, cancellationToken).ConfigureAwait(false) is not null)
                {
                    throw new InvalidStockMoveException($"Comanda {order.Number} are deja listă de culegere.");
                }
                var reserved = await ReservedAsync(cancellationToken).ConfigureAwait(false);
                var lines = new List<PickLine>();
                foreach (var product in order.Products())
                {
                    lines.AddRange(await AllocateAsync(product.Sku, product.Name, "", product.Quantity, reserved, cancellationToken).ConfigureAwait(false));
                }

                return await picks.SaveAsync(Pick.Prepare(order.Number, order.Client, lines, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// Caută din nou în stoc ce lipsește dintr-o listă de cules (marfa a intrat între timp):
    /// rândurile fără raft primesc rafturi, cât se găsește, după aceleași reguli ca la listă. Ce
    /// rămâne fără stoc rămâne lipsă.
    /// </summary>
    public Task<Pick> RefillAsync(int id, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var pick = await ChangingAsync(id, null, cancellationToken).ConfigureAwait(false);
                if (pick.Status != PickStatus.Open)
                {
                    throw new InvalidStockMoveException($"Comanda {pick.OrderNumber} e „{pick.Status.Title}”: nu se mai completează.");
                }
                if (!pick.Lines.Any(l => l.IsMissing))
                {
                    throw new InvalidStockMoveException($"Comanda {pick.OrderNumber} nu are lipsuri.");
                }
                var lines = await FilledAsync(pick, await ReservedAsync(cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                if (Located(lines) <= Located(pick.Lines))
                {
                    throw new InvalidStockMoveException($"Încă nu e stoc liber pentru: {string.Join(", ", Missing(pick.Lines))}.");
                }

                var saved = await picks.SaveAsync(pick.Refilled(lines), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.PickRefilled, pick.OrderNumber, new JsonObject
                {
                    ["missing"] = new JsonArray([.. Missing(saved.Lines).Select(name => (JsonNode?)name)]),
                }, cancellationToken).ConfigureAwait(false);

                return saved;
            },
            cancellationToken);

    /// <summary>Completează toate listele care se pot completa, fiecare în unitatea ei de lucru.</summary>
    /// <returns>Câte liste cu lipsuri s-au completat (măcar în parte), cele mai vechi întâi.</returns>
    public async Task<int> RefillAllAsync(CancellationToken cancellationToken = default)
    {
        var refilled = 0;
        foreach (var pick in await RefillableAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await RefillAsync(pick.Id!.Value, cancellationToken).ConfigureAwait(false);
                refilled++;
            }
            catch (InvalidStockMoveException)
            {
                // stocul liber s-a dus la o listă mai veche
            }
            catch (ConcurrentChangeException)
            {
                // altcineva a lucrat între timp pe listă (a completat-o sau a cules-o)
            }
        }

        return refilled;
    }

    /// <summary>
    /// Listele de cules cu lipsuri pentru care e acum stoc liber (măcar o parte), cele mai vechi
    /// întâi: fiecare ia din ce rămâne după cele dinaintea ei.
    /// </summary>
    public async Task<IReadOnlyList<Pick>> RefillableAsync(CancellationToken cancellationToken = default)
    {
        var reserved = await ReservedAsync(cancellationToken).ConfigureAwait(false);
        var found = new List<Pick>();
        foreach (var pick in await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false))
        {
            if (pick.Lines.Any(l => l.IsMissing)
                && Located(await FilledAsync(pick, reserved, cancellationToken).ConfigureAwait(false)) > Located(pick.Lines))
            {
                found.Add(pick);
            }
        }

        return found;
    }

    /// <summary>Listele pentru toate comenzile fără listă, fiecare în unitatea ei de lucru.</summary>
    /// <returns>Câte liste s-au făcut.</returns>
    public async Task<int> PrepareAllAsync(CancellationToken cancellationToken = default)
    {
        var pending = await PendingAsync(cancellationToken).ConfigureAwait(false);
        foreach (var order in pending)
        {
            await PrepareAsync(order, cancellationToken).ConfigureAwait(false);
        }

        return pending.Count;
    }

    /// <summary>S-a cules: de pe fiecare raft în zona de expediere.</summary>
    /// <param name="id">Lista.</param>
    /// <param name="picked">Poziția rândului → cât s-a cules (lipsă = tot).</param>
    /// <param name="seenVersion">
    /// Versiunea listei pe care a văzut-o cel care a cules: pozițiile din <paramref name="picked"/>
    /// sunt ale ei. Dacă lista s-a schimbat între timp (o completare a mutat rândurile), culegerea
    /// e refuzată. Null: fără verificarea asta.
    /// </param>
    /// <param name="cancellationToken">Oprește culegerea.</param>
    public Task<Pick> PickAsync(int id, IReadOnlyDictionary<int, decimal>? picked = null, int? seenVersion = null, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var pick = (await ChangingAsync(id, seenVersion, cancellationToken).ConfigureAwait(false)).Collect(picked ?? new Dictionary<int, decimal>(), user.Actor.Name, clock.GetLocalNow());
                var taken = pick.Lines.Where(l => l.Location is not null && (l.Picked ?? 0) > 0).ToList();
                foreach (var line in taken)
                {
                    // se culege doar marfă neexpirată
                    var lots = (await warehouse.LotsOfAsync(line.Sku, cancellationToken).ConfigureAwait(false)).Where(lot => lot.Location == line.Location).ToList();
                    var fresh = lots.Where(lot => !lot.IsExpired(Today())).Sum(lot => lot.Quantity);
                    if (fresh < line.Picked)
                    {
                        var expired = lots.Sum(lot => lot.Quantity) - fresh;
                        throw new InvalidStockMoveException($"Pe {line.Location} sunt doar {RomanianFormat.Quantity(fresh)} {line.Unit} de {line.Name}"
                            + (expired > 0 ? $" neexpirate ({RomanianFormat.Quantity(expired)} au expirat)." : "."));
                    }
                }
                foreach (var line in taken)
                {
                    await MoveAsync(MoveKind.Pick, line, line.Location!, Location.DispatchCode, pick, cancellationToken).ConfigureAwait(false);
                }
                var saved = await picks.SaveAsync(pick, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.PickDone, pick.OrderNumber, new JsonObject
                {
                    ["lines"] = pick.Lines.Count(l => (l.Picked ?? 0) > 0),
                    ["short"] = new JsonArray([.. pick.Lines.Where(l => (l.Picked ?? 0) < l.Quantity).Select(l => (JsonNode?)l.Name)]),
                }, cancellationToken).ConfigureAwait(false);

                return saved;
            },
            cancellationToken);

    /// <summary>
    /// Rândurile listei în ordinea traseului ales în simulare (<see cref="Pick.Reorder"/>): pozițiile
    /// lor din lista văzută (la <paramref name="seenVersion"/>), fiecare o dată.
    /// </summary>
    /// <param name="id">Lista.</param>
    /// <param name="order">Pozițiile rândurilor, în ordinea nouă.</param>
    /// <param name="seenVersion">Versiunea listei pe care s-a făcut traseul.</param>
    /// <param name="meters">Cât are traseul (pentru istoric), dacă se știe.</param>
    /// <param name="cancellationToken">Oprirea cererii.</param>
    public Task<Pick> ReorderAsync(int id, IReadOnlyList<int> order, int? seenVersion, int? meters = null, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var pick = await FoundAsync(id, cancellationToken).ConfigureAwait(false);
                if (seenVersion is { } seen && seen != pick.Version)
                {
                    throw pick.ChangedMeanwhile();
                }
                var saved = await picks.SaveAsync(pick.Reorder(order), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.PickRouted, pick.OrderNumber, new JsonObject
                {
                    ["stops"] = pick.Lines.Where(l => l.Location is not null).Select(l => l.Location).Distinct().Count(),
                    ["meters"] = meters,
                }, cancellationToken).ConfigureAwait(false);

                return saved;
            },
            cancellationToken);

    /// <summary>S-a încărcat: marfa culeasă iese din depozit.</summary>
    public async Task<Pick> LoadAsync(int id, CancellationToken cancellationToken = default) =>
        (await LoadAsync([id], cancellationToken).ConfigureAwait(false))[0];

    /// <summary>
    /// S-au încărcat împreună (o mașină): marfa culeasă a tuturor listelor iese din depozit, toată
    /// sau deloc.
    /// </summary>
    /// <remarks>
    /// Stocul produselor tuturor listelor se ține pe loc o dată, la început, ca două încărcări
    /// deodată să nu se aștepte una pe alta. Listele se citesc din nou după aceea: una încărcată
    /// între timp de altcineva e refuzată, fără să iasă ceva din depozit.
    /// </remarks>
    public Task<IReadOnlyList<Pick>> LoadAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync<IReadOnlyList<Pick>>(
            async () =>
            {
                var products = (await FoundAsync(ids, cancellationToken).ConfigureAwait(false)).SelectMany(p => p.Lines).Select(l => l.Sku);
                await LockAsync(products, cancellationToken).ConfigureAwait(false);

                var loaded = new List<Pick>();
                foreach (var found in await FoundAsync(ids, cancellationToken).ConfigureAwait(false))
                {
                    var pick = found.Load(clock.GetLocalNow());
                    foreach (var line in pick.Lines.Where(l => (l.Picked ?? 0) > 0))
                    {
                        await MoveAsync(MoveKind.Dispatch, line, Location.DispatchCode, null, pick, cancellationToken).ConfigureAwait(false);
                    }
                    loaded.Add(await picks.SaveAsync(pick, cancellationToken).ConfigureAwait(false));
                    await history.RecordAsync(HistoryAction.PickLoaded, pick.OrderNumber, new JsonObject { ["client"] = pick.Client }, cancellationToken).ConfigureAwait(false);
                }

                return loaded;
            },
            cancellationToken);

    /// <summary>Ce e promis listelor de cules, ca o copie care se poate completa pe parcurs.</summary>
    private async Task<Dictionary<(string Location, string Sku), decimal>> ReservedAsync(CancellationToken cancellationToken) =>
        new(await picks.ReservedAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// De pe ce rafturi se ia o cantitate dintr-un produs: în ordinea regulii de rotație a produsului
    /// (<see cref="RotationPolicy"/>; implicit FEFO: întâi raftul cu marfa care expiră mai repede,
    /// apoi cu cea mai veche), doar marfa neexpirată, fără rafturile blocate și fără ce e promis deja
    /// (<paramref name="reserved"/>, completat aici). Ce nu ajunge e un rând fără raft (lipsă).
    /// </summary>
    private async Task<List<PickLine>> AllocateAsync(
        string sku,
        string name,
        string unit,
        decimal need,
        Dictionary<(string Location, string Sku), decimal> reserved,
        CancellationToken cancellationToken)
    {
        var rule = await rotation.ForAsync(sku, cancellationToken).ConfigureAwait(false);
        var plan = rule.UsesRoute ? await rotation.PlanAsync(cancellationToken).ConfigureAwait(false) : LayoutPlan.Empty;
        var today = Today();
        var lots = await warehouse.LotsOfAsync(sku, cancellationToken).ConfigureAwait(false);
        unit = lots.Count > 0 ? lots[0].Unit : unit;

        // de unde se poate lua: rafturile neblocate, cu marfa lor neexpirată, fără ce e promis
        var sources = new List<StockSource>();
        foreach (var group in lots.Where(lot => !lot.IsExpired(today)).GroupBy(lot => lot.Location, StringComparer.Ordinal))
        {
            var location = await warehouse.LocationAsync(group.Key, cancellationToken).ConfigureAwait(false);
            var free = group.Sum(lot => lot.Quantity) - reserved.GetValueOrDefault((group.Key, sku));
            if (location is not { IsRack: true, IsBlocked: false } || free <= 0)
            {
                continue;
            }
            sources.Add(new StockSource(group.Key, free, [.. group.Select(LotFacts.Of)], plan.RouteIndex(group.Key), location.Level));
        }

        var lines = new List<PickLine>();
        foreach (var source in rule.OrderSources(sources, need))
        {
            if (need <= 0)
            {
                break;
            }
            var take = Math.Min(need, source.Free);
            lines.Add(new PickLine(sku, name, unit, take, source.Location));
            reserved[(source.Location, sku)] = reserved.GetValueOrDefault((source.Location, sku)) + take;
            need -= take;
        }
        if (need > 0)
        {
            lines.Add(new PickLine(sku, name, unit, need, null)); // fără stoc
        }

        return lines;
    }

    /// <summary>
    /// Rândurile listei cu lipsurile căutate din nou în stoc. Un raft găsit pentru un produs care
    /// se ia deja de acolo se adună la rândul lui (ca și lipsurile aceluiași produs).
    /// </summary>
    private async Task<List<PickLine>> FilledAsync(Pick pick, Dictionary<(string Location, string Sku), decimal> reserved, CancellationToken cancellationToken)
    {
        var lines = new List<PickLine>();
        foreach (var line in pick.Lines)
        {
            var found = line.IsMissing
                ? await AllocateAsync(line.Sku, line.Name, line.Unit, line.Quantity, reserved, cancellationToken).ConfigureAwait(false)
                : [line];
            foreach (var added in found)
            {
                var same = lines.FindIndex(l => l.Sku == added.Sku && l.Location == added.Location);
                if (same < 0)
                {
                    lines.Add(added);
                }
                else
                {
                    lines[same] = lines[same].Plus(added.Quantity);
                }
            }
        }

        return lines;
    }

    /// <summary>Cât din listă are raft.</summary>
    private static decimal Located(IEnumerable<PickLine> lines) => lines.Where(l => !l.IsMissing).Sum(l => l.Quantity);

    /// <summary>Produsele care lipsesc.</summary>
    private static List<string> Missing(IEnumerable<PickLine> lines) => [.. lines.Where(l => l.IsMissing).Select(l => l.Name)];

    // la culegere, doar marfă neexpirată (FEFO); la încărcare, ce e la expediere
    private async Task MoveAsync(MoveKind kind, PickLine line, string from, string? to, Pick pick, CancellationToken cancellationToken) =>
        await warehouse.RecordAsync(
            new StockMove(clock.GetLocalNow(), kind, line.Sku, line.Name, line.Unit, line.Picked ?? 0, from, to, pick.OrderNumber, user.Actor.Name)
            {
                FreshOn = kind == MoveKind.Pick ? Today() : null,
                Rotation = await rotation.ForAsync(line.Sku, cancellationToken).ConfigureAwait(false), // loturile pleacă în ordinea regulii produsului
            },
            cancellationToken).ConfigureAwait(false);

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>
    /// Lista pe care o schimbă pasul, cu stocul produselor ei ținut pe loc până la sfârșitul
    /// unității. Dacă cel care a cerut pasul a văzut altă versiune (<paramref name="seenVersion"/>),
    /// lista s-a schimbat între timp și pasul nu se face.
    /// </summary>
    /// <remarks>
    /// Lista se citește înainte de blocare (de acolo se știu produsele), deci poate fi veche cu o
    /// clipă: salvarea ei, cu versiunea citită aici, o refuză atunci (<see cref="IPickRepository.SaveAsync"/>).
    /// </remarks>
    private async Task<Pick> ChangingAsync(int id, int? seenVersion, CancellationToken cancellationToken)
    {
        var pick = await FoundAsync(id, cancellationToken).ConfigureAwait(false);
        if (seenVersion is { } seen && seen != pick.Version)
        {
            throw pick.ChangedMeanwhile();
        }
        await LockAsync(pick.Lines.Select(l => l.Sku), cancellationToken).ConfigureAwait(false);

        return pick;
    }

    private async Task<Pick> FoundAsync(int id, CancellationToken cancellationToken) =>
        await picks.FindAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidStockMoveException($"Nu există lista de culegere {id}.");

    private async Task<List<Pick>> FoundAsync(IEnumerable<int> ids, CancellationToken cancellationToken)
    {
        var found = new List<Pick>();
        foreach (var id in ids)
        {
            found.Add(await FoundAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return found;
    }

    /// <summary>Stocul produselor, pe loc până la sfârșitul unității de lucru.</summary>
    private Task LockAsync(IEnumerable<string> skus, CancellationToken cancellationToken) =>
        warehouse.LockAsync([.. skus.Distinct(StringComparer.Ordinal)], cancellationToken);
}
