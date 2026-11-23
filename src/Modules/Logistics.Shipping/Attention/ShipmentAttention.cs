using System.Globalization;
using Logistics.Platform.Attention;
using Logistics.Platform.Modules;
using Logistics.Shipping.Domain;

namespace Logistics.Shipping.Attention;

/// <summary>
/// Ce e de rezolvat la expedieri: cererile către transportator rămase fără răspuns (un AWB
/// poate exista la el fără să-l știm), problemele raportate de transportatori, expedierile din
/// zilele trecute rămase fără AWB, cele pe drum de la care nu mai vine nicio veste și
/// retururile din ultimele zile.
/// </summary>
public sealed class ShipmentAttention(IShipmentSearch shipments, TimeProvider clock) : IAttentionSource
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
        var unanswered = await shipments.UnansweredAsync(now - CarrierRequest.AnswerTime, cancellationToken).ConfigureAwait(false);
        if (unanswered > 0)
        {
            items.Add(new AttentionItem(
                "shipping.unanswered",
                Severity.Critical,
                unanswered == 1 ? "O expediere fără răspuns de la transportator" : $"{unanswered} expedieri fără răspuns de la transportator",
                "Nu se știe dacă AWB-ul s-a generat sau s-a anulat: verifică la transportator, apoi „Lămurește”.",
                "shipments"));
        }

        var issues = await shipments.CountAsync(new ShipmentQuery { Statuses = [ShipmentStatus.Issue] }, cancellationToken).ConfigureAwait(false);
        if (issues > 0)
        {
            var last = await shipments.LastIssueAsync(cancellationToken).ConfigureAwait(false);
            items.Add(new AttentionItem(
                "shipping.issue",
                Severity.Critical,
                issues == 1 ? "O expediere cu problemă" : $"{issues} expedieri cu probleme",
                last is { } issue ? $"Ultima: {issue.Note} ({issue.OrderNumber})." : "Raportate de transportator.",
                $"shipments?status={ShipmentStatus.Issue.Value}"));
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        var (count, oldest) = await shipments.ReadyBeforeAsync(today, cancellationToken).ConfigureAwait(false);
        if (count > 0 && oldest is { } day)
        {
            items.Add(new AttentionItem(
                "shipping.unbooked",
                Severity.Warning,
                count == 1 ? "O expediere fără AWB" : $"{count} expedieri fără AWB",
                $"Din planurile zilelor trecute; cea mai veche din {day.ToString("dd.MM", CultureInfo.InvariantCulture)}.",
                $"shipments?status={ShipmentStatus.Ready.Value}"));
        }

        var silent = await shipments.CountAsync(
            new ShipmentQuery
            {
                Statuses = [ShipmentStatus.Booked, ShipmentStatus.HandedOver, ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery],
                UpdatedBefore = now.AddDays(-SilentDays),
            },
            cancellationToken).ConfigureAwait(false);
        if (silent > 0)
        {
            items.Add(new AttentionItem(
                "shipping.silent",
                Severity.Warning,
                silent == 1 ? $"O expediere fără veste de {SilentDays} zile" : $"{silent} expedieri fără veste de {SilentDays} zile",
                "Pe drum, dar transportatorul n-a mai trimis nicio stare.",
                "shipments"));
        }

        var returned = await shipments.CountAsync(
            new ShipmentQuery { Statuses = [ShipmentStatus.Returned], UpdatedSince = now.AddDays(-ReturnedDays) },
            cancellationToken).ConfigureAwait(false);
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
