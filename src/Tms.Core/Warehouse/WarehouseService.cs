using System.Text.Json.Nodes;
using Tms.History;
using Tms.Inbound;
using Tms.Shared;

namespace Tms.Warehouse;

/// <summary>
/// Stocul depozitului: marfa recepționată intră în zona de recepție, de acolo se depozitează
/// pe rafturi (cu o locație sugerată), iar rafturile se pot bloca. Fiecare mișcare intră în
/// registrul de stoc; depozitarea și blocările, și în istoric.
/// </summary>
public sealed class WarehouseService(IWarehouseRepository warehouse, HistoryLog history, TimeProvider clock, ICurrentUser user)
{
    /// <summary>Cât se rotunjesc cantitățile (3 zecimale, ca în tabele).</summary>
    private const double Epsilon = 0.0005;

    /// <summary>
    /// Recepția unei sosiri: marfa bună (primită, fără cea deteriorată) intră în zona de
    /// recepție. Un produs al unui aviz intră o singură dată, oricâte ori s-ar cere.
    /// </summary>
    /// <returns>Câte produse au intrat.</returns>
    public async Task<int> ReceiveAsync(Arrival arrival, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var line in arrival.Lines)
        {
            var good = (line.Received ?? 0.0) - line.Damaged;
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
    }

    /// <summary>Ce așteaptă în zona de recepție, cel mai vechi întâi.</summary>
    public async Task<IReadOnlyList<StockItem>> WaitingAsync(CancellationToken cancellationToken = default) =>
        [.. (await warehouse.StockAtAsync(Location.ReceivingCode, cancellationToken).ConfigureAwait(false)).OrderBy(i => i.Since)];

    /// <summary>
    /// Unde să pună un produs: pe un raft unde e deja (neblocat) sau, altfel, pe primul raft gol
    /// și neblocat. Null dacă nu e niciun loc.
    /// </summary>
    public async Task<Location?> SuggestAsync(string productCode, CancellationToken cancellationToken = default)
    {
        foreach (var item in await warehouse.StockOfAsync(productCode, cancellationToken).ConfigureAwait(false))
        {
            if (await warehouse.LocationAsync(item.Location, cancellationToken).ConfigureAwait(false) is { IsRack: true, IsBlocked: false } location)
            {
                return location;
            }
        }
        var occupied = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false)).Select(i => i.Location).ToHashSet();

        return (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(l => l.IsRack && !l.IsBlocked && !occupied.Contains(l.Code));
    }

    /// <summary>Mută din zona de recepție pe raftul dat cantitatea dată dintr-un produs.</summary>
    public async Task<StockMove> PutawayAsync(string productCode, double quantity, string to, CancellationToken cancellationToken = default)
    {
        var target = await warehouse.LocationAsync(to, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidStockMoveException($"Nu există locația {to}.");
        if (!target.IsRack)
        {
            throw new InvalidStockMoveException($"Alege un raft, nu zona de {target.Title.ToLowerInvariant()}.");
        }
        if (target.IsBlocked)
        {
            throw new InvalidStockMoveException($"Locația {target.Code} e blocată: {target.BlockedReason}.");
        }
        var item = (await warehouse.StockAtAsync(Location.ReceivingCode, cancellationToken).ConfigureAwait(false)).FirstOrDefault(i => i.ProductCode == productCode)
            ?? throw new InvalidStockMoveException($"Produsul {productCode} nu e în zona de recepție.");
        if (quantity <= 0 || quantity > item.Quantity + Epsilon)
        {
            throw new InvalidStockMoveException($"Din {item.ProductName} poți depozita cel mult {Texts.Number(item.Quantity)} {item.Unit}.");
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
    }

    public async Task<Location> BlockAsync(string code, string reason, CancellationToken cancellationToken = default)
    {
        var location = (await GetAsync(code, cancellationToken).ConfigureAwait(false)).Block(reason);
        await warehouse.SaveLocationAsync(location, cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.LocationBlocked, location.Code, new JsonObject { ["reason"] = location.BlockedReason }, cancellationToken).ConfigureAwait(false);

        return location;
    }

    public async Task<Location> UnblockAsync(string code, CancellationToken cancellationToken = default)
    {
        var location = await GetAsync(code, cancellationToken).ConfigureAwait(false);
        if (!location.IsBlocked)
        {
            throw new InvalidStockMoveException($"Locația {code} nu e blocată.");
        }
        await warehouse.SaveLocationAsync(location.Unblock(), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.LocationUnblocked, location.Code, new JsonObject { ["reason"] = location.BlockedReason }, cancellationToken).ConfigureAwait(false);

        return location.Unblock();
    }

    private async Task<Location> GetAsync(string code, CancellationToken cancellationToken) =>
        await warehouse.LocationAsync(code, cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidStockMoveException($"Nu există locația {code}.");
}
