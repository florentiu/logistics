using System.Globalization;
using Logistics.Kernel;
using Logistics.Planning.Domain;
using Logistics.Platform.Attention;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Planning.Attention;

/// <summary>
/// Ce e de rezolvat în planul de azi, cât nu e confirmat: comenzile neplanificate, cursele
/// supraîncărcate și termenul de confirmare. În ultima oră dinainte de termen (și după el)
/// totul devine critic.
/// </summary>
public sealed class PlanAttention(PlanService planning, TimeProvider clock) : IAttentionSource
{
    /// <summary>Cu cât înainte de termen devine urgent (minute).</summary>
    private const int UrgentBefore = 60;

    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
        if (day.IsConfirmed || day.Plan.Orders.Count == 0)
        {
            return [];
        }

        var now = clock.GetLocalNow();
        var end = day.Settings.PlanningEnd;
        var deadline = RomanianClock.At(DateOnly.FromDateTime(now.DateTime).ToDateTime(TimeOnly.ParseExact(end, "HH:mm", CultureInfo.InvariantCulture)));
        var left = (int)Math.Floor((deadline - now).TotalSeconds / 60);
        var urgent = left <= UrgentBefore;
        List<AttentionItem> items = [];

        var open = day.Plan.OrdersWith(Method.Neplanificat).Count;
        if (open > 0)
        {
            items.Add(new AttentionItem(
                "planning.unplanned",
                urgent ? Severity.Critical : Severity.Warning,
                open == 1 ? "O comandă neplanificată" : $"{open} comenzi neplanificate",
                // aproape de termen, termenul are rândul lui
                urgent ? "Trebuie rezolvate înainte de confirmare." : $"Planul de azi se confirmă până la {end}.",
                "planning"));
        }

        var overloaded = day.Plan.OverloadedTrips();
        if (overloaded.Count > 0)
        {
            items.Add(new AttentionItem(
                "planning.overloaded",
                Severity.Critical,
                overloaded.Count == 1
                    ? $"{overloaded[0].Vehicle.Plate} e supraîncărcată"
                    : $"{overloaded.Count} curse supraîncărcate: {string.Join(", ", overloaded.Select(t => t.Vehicle.Plate))}",
                "Mută câteva comenzi pe altă mașină sau la un transportator.",
                "planning"));
        }

        if (left <= 0)
        {
            items.Add(new AttentionItem("planning.deadline", Severity.Critical, "Planul de azi nu e confirmat", $"Termenul a fost la {end}.", "planning"));
        }
        else if (urgent)
        {
            items.Add(new AttentionItem("planning.deadline", Severity.Critical, $"Planul de azi se confirmă până la {end}", $"Mai sunt {left} min.", "planning"));
        }

        return items;
    }
}
