using System.Globalization;
using Tms.Shipping;
using Tms.Web.Attention;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Shipping.Attention;

/// <summary>
/// Ce e de rezolvat la expedieri: cererile către transportator rămase fără răspuns (un AWB
/// poate exista la el fără să-l știm), problemele raportate de transportatori, expedierile din
/// zilele trecute rămase fără AWB, cele pe drum de la care nu mai vine nicio veste și
/// retururile din ultimele zile.
/// </summary>
public sealed class ShipmentAttention(Database database, TimeProvider clock) : IAttentionSource
{
    /// <summary>După câte zile fără nicio stare nouă o expediere pe drum e „fără veste”.</summary>
    private const int SilentDays = 3;

    /// <summary>Cât timp rămâne un retur în listă (zile).</summary>
    private const int ReturnedDays = 3;

    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        List<AttentionItem> items = [];
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);

        // ca CarrierRequest.IsUnanswered: apelul s-a terminat fără răspuns clar sau a trecut timpul de răspuns
        var unanswered = await db.ValueAsync<int>(
            "SELECT count(*) FROM shipments WHERE carrier_request IS NOT NULL AND (carrier_request_unknown OR carrier_request_at < @limit)",
            new { limit = DbValues.Local(now - CarrierRequest.AnswerTime) }).ConfigureAwait(false);
        if (unanswered > 0)
        {
            items.Add(new AttentionItem(
                "shipping.unanswered",
                Severity.Critical,
                unanswered == 1 ? "O expediere fără răspuns de la transportator" : $"{unanswered} expedieri fără răspuns de la transportator",
                "Nu se știe dacă AWB-ul s-a generat sau s-a anulat: verifică la transportator, apoi „Lămurește”.",
                "shipments"));
        }

        var issues = await CountAsync(db, [ShipmentStatus.Issue]).ConfigureAwait(false);
        if (issues > 0)
        {
            var last = await db.RowAsync(
                """
                SELECT shipment_events.note, shipments.order_number FROM shipment_events
                JOIN shipments ON shipments.id = shipment_events.shipment_id
                WHERE shipments.status = @issue AND shipment_events.status = @issue AND shipment_events.note <> ''
                ORDER BY shipment_events.at DESC LIMIT 1
                """,
                new { issue = ShipmentStatus.Issue.Value }).ConfigureAwait(false);
            items.Add(new AttentionItem(
                "shipping.issue",
                Severity.Critical,
                issues == 1 ? "O expediere cu problemă" : $"{issues} expedieri cu probleme",
                last is not null ? $"Ultima: {last.GetString("note")} ({last.GetString("order_number")})." : "Raportate de transportator.",
                $"shipments?status={ShipmentStatus.Issue.Value}"));
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        var unbooked = await db.RowAsync(
            "SELECT count(*) AS n, min(plan_date) AS oldest FROM shipments WHERE status = @ready AND plan_date < @today",
            new { ready = ShipmentStatus.Ready.Value, today }).ConfigureAwait(false);
        var count = unbooked!.GetInt32("n");
        if (count > 0)
        {
            items.Add(new AttentionItem(
                "shipping.unbooked",
                Severity.Warning,
                count == 1 ? "O expediere fără AWB" : $"{count} expedieri fără AWB",
                $"Din planurile zilelor trecute; cea mai veche din {unbooked.GetDay("oldest").ToString("dd.MM", CultureInfo.InvariantCulture)}.",
                $"shipments?status={ShipmentStatus.Ready.Value}"));
        }

        var silent = await CountAsync(db, [ShipmentStatus.Booked, ShipmentStatus.HandedOver, ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery], before: now.AddDays(-SilentDays)).ConfigureAwait(false);
        if (silent > 0)
        {
            items.Add(new AttentionItem(
                "shipping.silent",
                Severity.Warning,
                silent == 1 ? $"O expediere fără veste de {SilentDays} zile" : $"{silent} expedieri fără veste de {SilentDays} zile",
                "Pe drum, dar transportatorul n-a mai trimis nicio stare.",
                "shipments"));
        }

        var returned = await CountAsync(db, [ShipmentStatus.Returned], after: now.AddDays(-ReturnedDays)).ConfigureAwait(false);
        if (returned > 0)
        {
            items.Add(new AttentionItem(
                "shipping.returned",
                Severity.Info,
                returned == 1 ? "O expediere întoarsă" : $"{returned} expedieri întoarse",
                $"În ultimele {ReturnedDays} zile.",
                $"shipments?status={ShipmentStatus.Returned.Value}"));
        }

        return items;
    }

    private static Task<int> CountAsync(DbSession db, ShipmentStatus[] statuses, DateTimeOffset? before = null, DateTimeOffset? after = null) =>
        db.ValueAsync<int>(
            "SELECT count(*) FROM shipments WHERE status = ANY(@statuses)"
                + (before is null ? "" : " AND updated_at < @before")
                + (after is null ? "" : " AND updated_at >= @after"),
            new
            {
                statuses = statuses.Select(s => s.Value).ToArray(),
                before = before is { } b ? DbValues.Local(b) : (DateTime?)null,
                after = after is { } a ? DbValues.Local(a) : (DateTime?)null,
            });
}
