using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Counts;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Stocul depozitului: marfa recepționată intră în zona de recepție, de acolo se depozitează
/// pe rafturi (cu o locație sugerată, după clasele de marfă din configurația publicată), iar
/// rafturile se pot bloca. Marfa se poate muta de pe un raft pe altul. Un rând exclusiv al unei
/// clase nu primește altă marfă. Fiecare mișcare intră în
/// registrul de stoc; depozitarea și blocările, și în istoric.
/// </summary>
/// <remarks>
/// Fiecare pas care scrie e o unitate de lucru (<see cref="IUnitOfWork"/>): stocul, registrul
/// și istoricul se salvează împreună sau deloc. Un pas care mută marfă ține întâi pe loc
/// stocul produselor lui (<see cref="IWarehouseRepository.LockAsync"/>), deci ce verifică (cât
/// e în recepție, ce a intrat deja de la un aviz) rămâne adevărat până salvează.
/// </remarks>
public sealed class WarehouseService(
    IWarehouseRepository warehouse,
    ILayoutStore layouts,
    IPickRepository picks,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>Ce știe depozitul din configurația publicată (clasele de marfă, distanțele, drumul); fără ea, nimic.</summary>
    public async Task<LayoutPlan> PlanAsync(CancellationToken cancellationToken = default) =>
        LayoutPlan.Of((await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false))?.Layout);

    /// <summary>
    /// Recepția unei sosiri: marfa bună (primită, fără cea deteriorată) intră în zona de
    /// recepție, toată sau deloc. Un produs al unui aviz intră o singură dată, oricâte ori s-ar
    /// cere. Pornită din recepția sosirii, face parte din unitatea ei de lucru.
    /// </summary>
    /// <returns>Câte produse au intrat.</returns>
    public Task<int> ReceiveAsync(Arrival arrival, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await warehouse.LockAsync([.. arrival.Lines.Select(l => l.Code).Distinct(StringComparer.Ordinal)], cancellationToken).ConfigureAwait(false);
                var count = 0;
                foreach (var line in arrival.Lines)
                {
                    var good = (line.Received ?? 0) - line.Damaged;
                    if (good <= 0 || await warehouse.HasReceiptAsync(arrival.Number, line.Code, cancellationToken).ConfigureAwait(false))
                    {
                        continue;
                    }
                    await warehouse.RecordAsync(new StockMove(
                        arrival.ReceivedAt ?? clock.GetLocalNow(), MoveKind.Receipt, line.Code, line.Name, line.Unit, good,
                        null, Location.ReceivingCode, arrival.Number, user.Actor.Name), cancellationToken).ConfigureAwait(false);
                    count++;
                }

                return count;
            },
            cancellationToken);

    /// <summary>Ce așteaptă în zona de recepție, cel mai vechi întâi.</summary>
    public async Task<IReadOnlyList<StockItem>> WaitingAsync(CancellationToken cancellationToken = default) =>
        [.. (await warehouse.StockAtAsync(Location.ReceivingCode, cancellationToken).ConfigureAwait(false)).OrderBy(i => i.Since)];

    /// <summary>
    /// Unde să pună un produs: pe un raft unde e deja (neblocat, care îl primește) sau, altfel, pe
    /// cel mai potrivit raft gol și neblocat: întâi rândurile clasei lui de marfă, apoi cele fără
    /// clasă, apoi cele doar preferate de altă clasă (niciodată unul exclusiv al altei clase), cel
    /// mai aproape de recepție, cel mai jos (<see cref="LayoutPlan.Rank"/>). Fără configurație
    /// publicată: primul raft gol, în ordinea codurilor. Null dacă nu e niciun loc.
    /// </summary>
    /// <param name="productCode">Produsul.</param>
    /// <param name="except">Un raft care nu se sugerează (cel de pe care se mută marfa).</param>
    /// <param name="cancellationToken">Oprește citirea.</param>
    public async Task<Location?> SuggestAsync(string productCode, string? except = null, CancellationToken cancellationToken = default) =>
        Suggest(productCode, await PlanAsync(cancellationToken).ConfigureAwait(false), await SuggestionDataAsync(cancellationToken).ConfigureAwait(false), except);

    /// <summary>Sugestiile pentru mai multe produse deodată (pagina Depozitare): o singură citire a locațiilor și a stocului.</summary>
    public async Task<IReadOnlyDictionary<string, Location?>> SuggestAllAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(cancellationToken).ConfigureAwait(false);
        var data = await SuggestionDataAsync(cancellationToken).ConfigureAwait(false);

        return productCodes.Distinct(StringComparer.Ordinal).ToDictionary(code => code, code => Suggest(code, plan, data, null), StringComparer.Ordinal);
    }

    private async Task<(IReadOnlyList<Location> Locations, IReadOnlyList<StockItem> Stock)> SuggestionDataAsync(CancellationToken cancellationToken) =>
        (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false), await warehouse.StockAsync(cancellationToken).ConfigureAwait(false));

    private static Location? Suggest(string productCode, LayoutPlan plan, (IReadOnlyList<Location> Locations, IReadOnlyList<StockItem> Stock) data, string? except)
    {
        var racks = data.Locations.Where(l => l.IsRack && !l.IsBlocked && l.Code != except && plan.Accepts(l.Code, productCode)).ToDictionary(l => l.Code, StringComparer.Ordinal);
        // unde e deja, cea mai veche marfă întâi
        foreach (var item in data.Stock.Where(i => i.ProductCode == productCode).OrderBy(i => i.Since).ThenBy(i => i.Location, StringComparer.Ordinal))
        {
            if (racks.TryGetValue(item.Location, out var here))
            {
                return here;
            }
        }
        var occupied = data.Stock.Select(i => i.Location).ToHashSet(StringComparer.Ordinal);

        // la potrivire egală, ordinea codurilor (cea din LocationsAsync)
        return data.Locations
            .Select((location, index) => (location, index))
            .Where(entry => racks.ContainsKey(entry.location.Code) && !occupied.Contains(entry.location.Code))
            .OrderBy(entry => plan.Rank(entry.location.Code, productCode))
            .ThenBy(entry => entry.index)
            .Select(entry => entry.location)
            .FirstOrDefault();
    }

    /// <summary>Mută din zona de recepție pe raftul dat cantitatea dată dintr-un produs.</summary>
    public Task<StockMove> PutawayAsync(string productCode, decimal quantity, string to, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await warehouse.LockAsync([productCode], cancellationToken).ConfigureAwait(false);
                // raftul rămâne în configurație până se salvează depozitarea (o publicare care îl scoate așteaptă)
                await warehouse.LockLocationsAsync([to], cancellationToken).ConfigureAwait(false);
                var target = await TargetAsync(to, productCode, cancellationToken).ConfigureAwait(false);
                var item = (await warehouse.StockAtAsync(Location.ReceivingCode, cancellationToken).ConfigureAwait(false)).FirstOrDefault(i => i.ProductCode == productCode)
                    ?? throw new InvalidStockMoveException($"Produsul {productCode} nu e în zona de recepție.");
                if (!Quantities.IsExact(quantity))
                {
                    throw new InvalidStockMoveException($"Cantitatea are cel mult {Quantities.Decimals} zecimale.");
                }
                if (quantity <= 0 || quantity > item.Quantity)
                {
                    throw new InvalidStockMoveException($"Din {item.ProductName} poți depozita cel mult {RomanianFormat.Quantity(item.Quantity)} {item.Unit}.");
                }

                var move = new StockMove(clock.GetLocalNow(), MoveKind.Putaway, item.ProductCode, item.ProductName, item.Unit, quantity, Location.ReceivingCode, target.Code, "", user.Actor.Name);
                await warehouse.RecordAsync(move, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.StockPutaway, item.ProductCode, new JsonObject
                {
                    ["name"] = item.ProductName,
                    ["quantity"] = quantity,
                    ["unit"] = item.Unit,
                    ["to"] = target.Code,
                }, cancellationToken).ConfigureAwait(false);

                return move;
            },
            cancellationToken);

    /// <summary>
    /// Mută o cantitate dintr-un produs de pe un raft pe altul. Marfa își păstrează ora recepției
    /// (pleacă întâi cea mai veche). Se poate goli și un raft blocat; raftul-țintă e ales după
    /// aceleași reguli ca la depozitare (neblocat, nu un rând exclusiv al altei clase). Ce e promis
    /// listelor de culegere de pe raftul de plecare nu se mută.
    /// </summary>
    public Task<StockMove> RelocateAsync(string productCode, decimal quantity, string from, string to, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                await warehouse.LockAsync([productCode], cancellationToken).ConfigureAwait(false);
                // raftul-țintă rămâne în configurație până se salvează mutarea
                await warehouse.LockLocationsAsync([from, to], cancellationToken).ConfigureAwait(false);
                if (from == to)
                {
                    throw new InvalidStockMoveException("Alege alt raft decât cel de pe care muți.");
                }
                var source = await warehouse.LocationAsync(from, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidStockMoveException($"Nu există locația {from}.");
                if (!source.IsRack)
                {
                    throw new InvalidStockMoveException("Se mută doar de pe un raft: din recepție se depozitează, din expediere se încarcă.");
                }
                if (StockCount.Holds(source))
                {
                    throw new InvalidStockMoveException($"Raftul {from} e la inventar ({source.BlockedReason}): marfa rămâne pe loc până se închide inventarul.");
                }
                var target = await TargetAsync(to, productCode, cancellationToken).ConfigureAwait(false);
                var item = (await warehouse.StockAtAsync(from, cancellationToken).ConfigureAwait(false)).FirstOrDefault(i => i.ProductCode == productCode)
                    ?? throw new InvalidStockMoveException($"Produsul {productCode} nu e pe {from}.");
                if (!Quantities.IsExact(quantity))
                {
                    throw new InvalidStockMoveException($"Cantitatea are cel mult {Quantities.Decimals} zecimale.");
                }
                var promised = (await picks.ReservedAsync(cancellationToken).ConfigureAwait(false)).GetValueOrDefault((from, productCode));
                var free = item.Quantity - promised;
                if (quantity <= 0 || quantity > free)
                {
                    var amount = RomanianFormat.Quantity(item.Quantity);
                    throw new InvalidStockMoveException(promised > 0
                        ? $"Pe {from} sunt {amount} {item.Unit} de {item.ProductName}, dintre care {RomanianFormat.Quantity(promised)} promise listelor de culegere: poți muta cel mult {RomanianFormat.Quantity(Math.Max(0, free))} {item.Unit}."
                        : $"Din {item.ProductName} poți muta cel mult {amount} {item.Unit}.");
                }

                var move = new StockMove(clock.GetLocalNow(), MoveKind.Relocate, item.ProductCode, item.ProductName, item.Unit, quantity, source.Code, target.Code, "", user.Actor.Name);
                await warehouse.RecordAsync(move, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.StockRelocated, item.ProductCode, new JsonObject
                {
                    ["name"] = item.ProductName,
                    ["quantity"] = quantity,
                    ["unit"] = item.Unit,
                    ["from"] = source.Code,
                    ["to"] = target.Code,
                }, cancellationToken).ConfigureAwait(false);

                return move;
            },
            cancellationToken);

    public Task<Location> BlockAsync(string code, string reason, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var current = await GetAsync(code, cancellationToken).ConfigureAwait(false);
                Counting(current);
                var location = current.Block(reason);
                await warehouse.SaveLocationAsync(location, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.LocationBlocked, location.Code, new JsonObject { ["reason"] = location.BlockedReason }, cancellationToken).ConfigureAwait(false);

                return location;
            },
            cancellationToken);

    public Task<Location> UnblockAsync(string code, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var location = await GetAsync(code, cancellationToken).ConfigureAwait(false);
                Counting(location);
                if (!location.IsBlocked)
                {
                    throw new InvalidStockMoveException($"Locația {code} nu e blocată.");
                }
                await warehouse.SaveLocationAsync(location.Unblock(), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.LocationUnblocked, location.Code, new JsonObject { ["reason"] = location.BlockedReason }, cancellationToken).ConfigureAwait(false);

                return location.Unblock();
            },
            cancellationToken);

    /// <summary>Raftul pe care se pune marfa (depozitare, mutare): există, e raft, nu e blocat și primește produsul.</summary>
    private async Task<Location> TargetAsync(string code, string productCode, CancellationToken cancellationToken)
    {
        var target = await warehouse.LocationAsync(code, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidStockMoveException($"Nu există locația {code}.");
        if (!target.IsRack)
        {
            throw new InvalidStockMoveException($"Alege un raft, nu zona de {target.Title.ToLowerInvariant()}.");
        }
        if (target.IsBlocked)
        {
            throw new InvalidStockMoveException($"Locația {target.Code} e blocată: {target.BlockedReason}.");
        }
        var plan = await PlanAsync(cancellationToken).ConfigureAwait(false);
        if (!plan.Accepts(target.Code, productCode))
        {
            throw new InvalidStockMoveException($"Raftul {target.Code} e doar pentru marfa din clasa {plan.ClassAt(target.Code)!.Name}.");
        }

        return target;
    }

    /// <summary>Un raft la inventar rămâne blocat de el până se închide (sau se anulează) inventarul.</summary>
    private static void Counting(Location location)
    {
        if (StockCount.Holds(location))
        {
            throw new InvalidStockMoveException($"Raftul {location.Code} e la inventar ({location.BlockedReason}): se deblochează când se închide inventarul.");
        }
    }

    private async Task<Location> GetAsync(string code, CancellationToken cancellationToken) =>
        await warehouse.LocationAsync(code, cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidStockMoveException($"Nu există locația {code}.");
}
