using System.Globalization;
using Logistics.Domain.Shipping;
using Logistics.Web.Attention;
using Logistics.Web.Shell;

namespace Logistics.Web.Shipping;

/// <summary>
/// Ce e de rezolvat la expedieri: cererile către transportator rămase fără răspuns (un AWB
/// poate exista la el fără să-l știm), problemele raportate de transportatori, expedierile din
/// zilele trecute rămase fără AWB, cele pe drum de la care nu mai vine nicio veste și
/// retururile din ultimele zile.
/// </summary>
public sealed class ShipmentAttention(IShipmentAlerts alerts, TimeProvider clock) : IAttentionSource
{
    /// <summary>După câte zile fără nicio stare nouă o expediere pe drum e „fără veste”.</summary>
    private const int SilentDays = 3;

    /// <summary>Cât timp rămâne un retur în listă (zile).</summary>
    private const int ReturnedDays = 3;

    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        List<AttentionItem> items = [];

        // ca CarrierRequest.IsUnanswered: apelul s-a terminat fără răspuns clar sau a trecut timpul de răspuns
        var unanswered = await alerts.UnansweredAsync(now - CarrierRequest.AnswerTime, cancellationToken).ConfigureAwait(false);
        if (unanswered > 0)
        {
            items.Add(new AttentionItem(
                "shipping.unanswered",
                Severity.Critical,
                unanswered == 1 ? "O expediere fără răspuns de la transportator" : $"{unanswered} expedieri fără răspuns de la transportator",
                "Nu se știe dacă AWB-ul s-a generat sau s-a anulat: verifică la transportator, apoi „Lămurește”.",
                "shipments"));
        }

        var issues = await alerts.CountAsync([ShipmentStatus.Issue], cancellationToken: cancellationToken).ConfigureAwait(false);
        if (issues > 0)
        {
            var last = await alerts.LastIssueAsync(cancellationToken).ConfigureAwait(false);
            items.Add(new AttentionItem(
                "shipping.issue",
                Severity.Critical,
                issues == 1 ? "O expediere cu problemă" : $"{issues} expedieri cu probleme",
                last is { } issue ? $"Ultima: {issue.Note} ({issue.OrderNumber})." : "Raportate de transportator.",
                $"shipments?status={ShipmentStatus.Issue.Value}"));
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        var (count, oldest) = await alerts.ReadyBeforeAsync(today, cancellationToken).ConfigureAwait(false);
        if (count > 0 && oldest is { } day)
        {
            items.Add(new AttentionItem(
                "shipping.unbooked",
                Severity.Warning,
                count == 1 ? "O expediere fără AWB" : $"{count} expedieri fără AWB",
                $"Din planurile zilelor trecute; cea mai veche din {day.ToString("dd.MM", CultureInfo.InvariantCulture)}.",
                $"shipments?status={ShipmentStatus.Ready.Value}"));
        }

        var silent = await alerts.CountAsync(
            [ShipmentStatus.Booked, ShipmentStatus.HandedOver, ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery],
            updatedBefore: now.AddDays(-SilentDays),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (silent > 0)
        {
            items.Add(new AttentionItem(
                "shipping.silent",
                Severity.Warning,
                silent == 1 ? $"O expediere fără veste de {SilentDays} zile" : $"{silent} expedieri fără veste de {SilentDays} zile",
                "Pe drum, dar transportatorul n-a mai trimis nicio stare.",
                "shipments"));
        }

        var returned = await alerts.CountAsync([ShipmentStatus.Returned], updatedSince: now.AddDays(-ReturnedDays), cancellationToken: cancellationToken).ConfigureAwait(false);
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
}
