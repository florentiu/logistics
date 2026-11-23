using System.Globalization;
using System.Net;
using Logistics.Inbound.Domain;
using Logistics.Platform.Attention;
using Logistics.Platform.Modules;

namespace Logistics.Inbound.Attention;

/// <summary>
/// Ce e de rezolvat la sosiri: camioanele întârziate peste toleranță (critic), cele care
/// așteaptă prea mult la poartă și recepțiile cu diferențe nelămurite.
/// </summary>
public sealed class ArrivalAttention(IArrivalRepository arrivals, InboundRules rules, TimeProvider clock) : IAttentionSource
{
    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        var date = DateOnly.FromDateTime(now.DateTime);
        var today = await arrivals.OfDayAsync(date, cancellationToken).ConfigureAwait(false);
        var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        List<AttentionItem> items = [];

        var late = today.Where(a => a.MinutesLate(now) > rules.GraceMinutes).ToList();
        if (late.Count > 0)
        {
            var first = late[0];
            items.Add(new AttentionItem(
                "inbound.late",
                Severity.Critical,
                late.Count == 1 ? $"{first.Number} întârzie {first.MinutesLate(now)} min" : $"{late.Count} camioane întârziate",
                late.Count == 1
                    ? $"{first.Supplier}, programat la {Time(first.ExpectedAt)}" + (first.Dock is { } dock ? $" pe rampa {dock}." : ".")
                    : $"Cel mai întârziat: {MostLate(late, now)}.",
                $"inbound?date={day}&status={WebUtility.UrlEncode(ArrivalStatus.Scheduled.Value)}"));
        }

        var waiting = today.Where(a => a.MinutesAtGate(now) >= rules.GateWaitMinutes).ToList();
        if (waiting.Count > 0)
        {
            items.Add(new AttentionItem(
                "inbound.gate",
                Severity.Warning,
                waiting.Count == 1 ? $"Un camion așteaptă la poartă de {waiting[0].MinutesAtGate(now)} min" : $"{waiting.Count} camioane așteaptă la poartă",
                "Trimite-le la o rampă liberă.",
                $"inbound?date={day}&status={WebUtility.UrlEncode(ArrivalStatus.AtGate.Value)}"));
        }

        var issues = await arrivals.WithOpenIssuesAsync(cancellationToken).ConfigureAwait(false);
        if (issues.Count > 0)
        {
            items.Add(new AttentionItem(
                "inbound.issues",
                Severity.Warning,
                issues.Count == 1 ? $"Diferențe la recepția {issues[0].Number}" : $"{issues.Count} recepții cu diferențe",
                "Lipsuri, plusuri sau marfă deteriorată, de lămurit cu furnizorul; cea mai veche din " + issues[0].ReceivedAt?.ToString("dd.MM", CultureInfo.InvariantCulture) + ".",
                "inbound/issues"));
        }

        return items;
    }

    private static string Time(DateTimeOffset at) => at.ToString("HH:mm", CultureInfo.InvariantCulture);

    // cel mai întârziat (la egalitate, primul din listă, ca usort)
    private static string MostLate(List<Arrival> late, DateTimeOffset now)
    {
        var most = late.OrderByDescending(a => a.MinutesLate(now)).First();

        return $"{most.Number}, {most.MinutesLate(now)} min";
    }
}
