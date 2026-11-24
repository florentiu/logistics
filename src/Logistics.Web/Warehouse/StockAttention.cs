using System.Globalization;
using Logistics.Domain.Warehouse;
using Logistics.Web.Attention;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Ce e de rezolvat în depozit: listele cu lipsuri care se pot completa acum din stoc, comenzile
/// care nu au stoc destul, listele de culegere rămase nefăcute, marfa care stă în zona de
/// recepție de prea mult timp (ocupă spațiul de la rampe și nu se poate culege), comenzile fără
/// listă, marfa de pe rânduri exclusive ale altei clase de marfă, locațiile cu mai mult decât
/// încape în ele, loturile expirate sau care expiră curând și locațiile blocate.
/// </summary>
public sealed class StockAttention(
    WarehouseService service,
    IWarehouseRepository warehouse,
    PickingService picking,
    IPickRepository picks,
    TimeProvider clock) : IAttentionSource
{
    /// <summary>După câte ore marfa din recepție e „de depozitat”.</summary>
    private const int WaitingHours = 2;

    /// <summary>După câte ore o listă de culegere nefăcută e întârziată.</summary>
    private const int PickHours = 3;

    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        List<AttentionItem> items = [];
        var now = clock.GetLocalNow();
        var open = await picks.WithStatusAsync(PickStatus.Open, cancellationToken).ConfigureAwait(false);

        // lipsurile: cele care se pot completa din stocul intrat între timp sunt de făcut acum
        var refillable = await picking.RefillableAsync(cancellationToken).ConfigureAwait(false);
        if (refillable.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.refill",
                Severity.Warning,
                refillable.Count == 1 ? $"Lista comenzii {refillable[0].OrderNumber} se poate completa din stoc" : $"{refillable.Count} liste se pot completa din stoc",
                "Marfa care lipsea a intrat între timp. Completează lipsurile din pagina Culegere.",
                "warehouse/picking"));
        }

        var completable = refillable.Select(p => p.Id).ToHashSet();
        var shortOnes = open.Where(p => p.IsShort && !completable.Contains(p.Id)).ToList();
        if (shortOnes.Count > 0)
        {
            var missing = shortOnes.SelectMany(p => p.Lines.Where(l => l.IsMissing).Select(l => l.Name)).Distinct().ToList();
            items.Add(new AttentionItem(
                "warehouse.short",
                Severity.Warning,
                shortOnes.Count == 1 ? $"Comanda {shortOnes[0].OrderNumber} nu are stoc destul" : $"{shortOnes.Count} comenzi nu au stoc destul",
                $"Lipsesc: {string.Join(", ", missing.Take(4))}{(missing.Count > 4 ? " …" : "")}.",
                "warehouse/picking"));
        }

        var late = open.Where(p => p.CreatedAt <= now.AddHours(-PickHours)).ToList();
        if (late.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.picking",
                Severity.Warning,
                late.Count == 1 ? $"Comanda {late[0].OrderNumber} nu e culeasă" : $"{late.Count} comenzi neculese",
                $"Listele de culegere așteaptă de peste {PickHours} ore; cea mai veche de la {Format(late[0].CreatedAt)}.",
                "warehouse/picking"));
        }

        var waiting = (await service.WaitingAsync(cancellationToken).ConfigureAwait(false)).Where(i => i.Since <= now.AddHours(-WaitingHours)).ToList();
        if (waiting.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.putaway",
                Severity.Warning,
                waiting.Count == 1 ? $"{waiting[0].ProductName} așteaptă depozitarea" : $"{waiting.Count} produse așteaptă depozitarea",
                $"În zona de recepție de peste {WaitingHours} ore; cel mai vechi de la {Format(waiting[0].Since)}.",
                "warehouse/putaway"));
        }

        var pending = (await picking.PendingAsync(cancellationToken).ConfigureAwait(false)).Count;
        if (pending > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.pending",
                Severity.Info,
                pending == 1 ? "O comandă fără listă de culegere" : $"{pending} comenzi fără listă de culegere",
                "Fă listele din pagina Culegere.",
                "warehouse/picking"));
        }

        // marfă pe un rând exclusiv al altei clase (pusă înainte ca rândul să fie al clasei)
        var plan = await service.PlanAsync(cancellationToken).ConfigureAwait(false);
        var misplaced = (await warehouse.StockAsync(cancellationToken).ConfigureAwait(false))
            .Where(item => plan.Knows(item.Location) && !plan.Accepts(item.Location, item.ProductCode))
            .OrderBy(item => item.Location, StringComparer.Ordinal)
            .ToList();
        if (misplaced.Count > 0)
        {
            var first = misplaced[0];
            items.Add(new AttentionItem(
                "warehouse.class",
                Severity.Warning,
                misplaced.Count == 1
                    ? $"{first.ProductName} e pe un raft doar pentru {plan.ClassAt(first.Location)!.Name}"
                    : $"{misplaced.Count} produse sunt pe rafturi ale altei clase de marfă",
                misplaced.Count == 1
                    ? $"Raftul {first.Location}: mută marfa pe un raft potrivit."
                    : $"{string.Join(", ", misplaced.Take(5).Select(i => $"{i.Location} ({i.ProductCode})"))}{(misplaced.Count > 5 ? " …" : "")}.",
                misplaced.Count == 1 ? $"warehouse/locations?view=3d&q={Uri.EscapeDataString(first.Location)}" : "warehouse/locations?view=3d"));
        }

        // locații cu mai mult decât iau (o fișă de produs sau o sarcină schimbată după ce s-a pus marfa)
        var over = (await service.FillAsync(cancellationToken).ConfigureAwait(false))
            .Where(pair => pair.Value.IsOver)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToList();
        if (over.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.capacity",
                Severity.Warning,
                over.Count == 1 ? $"Pe {over[0].Key} e mai mult decât încape" : $"{over.Count} locații au mai mult decât încape",
                over.Count == 1
                    ? $"Ar fi {over[0].Value.Worst()}: mută o parte pe alt raft."
                    : $"{string.Join(", ", over.Take(5).Select(pair => $"{pair.Key} ({pair.Value.Percent}%)"))}{(over.Count > 5 ? " …" : "")}.",
                over.Count == 1 ? $"warehouse/locations?view=3d&q={Uri.EscapeDataString(over[0].Key)}" : "warehouse/locations"));
        }

        // loturile expirate (nu se mai culeg) și cele care expiră curând
        var today = DateOnly.FromDateTime(now.DateTime);
        var lots = (await warehouse.LotsAsync(cancellationToken).ConfigureAwait(false)).Where(lot => lot.Expires is not null).OrderBy(lot => lot.Expires).ThenBy(lot => lot.Location, StringComparer.Ordinal).ToList();
        var expired = lots.Where(lot => lot.IsExpired(today)).ToList();
        if (expired.Count > 0)
        {
            var first = expired[0];
            items.Add(new AttentionItem(
                "warehouse.expired",
                Severity.Warning,
                expired.Count == 1 ? $"{first.ProductName} a expirat pe {Location.TitleOf(first.Location)}" : $"{expired.Count} loturi expirate în depozit",
                expired.Count == 1
                    ? $"{Lots.Title(first.Batch, first.Expires)} · {Logistics.Domain.Shared.RomanianFormat.Quantity(first.Quantity)} {first.Unit}. Nu se mai culege: mut-o deoparte (carantină) sau scoate-o la inventar."
                    : $"{string.Join(", ", expired.Take(5).Select(lot => $"{lot.Location} ({lot.ProductCode})"))}{(expired.Count > 5 ? " …" : "")}. Nu se mai culeg.",
                expired.Count == 1 ? $"warehouse/locations?q={Uri.EscapeDataString(first.Location)}" : "warehouse"));
        }
        var soon = lots.Where(lot => Lots.IsSoon(lot.Expires, today)).ToList();
        if (soon.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.expiring",
                Severity.Info,
                soon.Count == 1 ? $"{soon[0].ProductName} expiră pe {Lots.Date(soon[0].Expires!.Value)}" : $"{soon.Count} loturi expiră în {Lots.SoonDays} de zile",
                $"{string.Join(", ", soon.Take(5).Select(lot => $"{lot.ProductCode} pe {lot.Location} ({Lots.Date(lot.Expires!.Value)})"))}{(soon.Count > 5 ? " …" : "")}.",
                "warehouse"));
        }

        var blocked = (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false)).Where(l => l.IsBlocked).ToList();
        if (blocked.Count > 0)
        {
            items.Add(new AttentionItem(
                "warehouse.blocked",
                Severity.Info,
                blocked.Count == 1 ? $"Locația {blocked[0].Code} e blocată" : $"{blocked.Count} locații blocate",
                blocked.Count == 1 ? $"{blocked[0].BlockedReason}." : $"{string.Join(", ", blocked.Take(5).Select(l => l.Code))}{(blocked.Count > 5 ? " …" : "")}.",
                "warehouse/locations"));
        }

        return items;
    }

    private static string Format(DateTimeOffset at) => at.ToString("dd.MM, HH:mm", CultureInfo.InvariantCulture);
}
