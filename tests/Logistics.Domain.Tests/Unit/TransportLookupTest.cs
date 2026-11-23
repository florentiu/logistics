using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Unde pleacă o comandă oarecare: din planul de azi, mâine, dintr-un plan confirmat sau
/// necunoscut (ziua de test: 18.11.2026, 17:00).
/// </summary>
public sealed class TransportLookupTest
{
    private const string Old = "CMD-30001"; // primită pe 12.11: nu e în planul de azi

    private readonly InMemoryDomain core = new();

    [Fact]
    public async Task EachOrderGetsWhatWeKnowAboutIt()
    {
        var day = await core.Service().PlanAsync();
        var today = day.Plan.Orders[0];
        var late = day.Tomorrow[0].Number; // intrată azi după ora limită
        await Confirm(Old, "platforma", "Mutată manual");

        var found = await Lookup().FindAsync(day, [today.Order.Number, late, Old, "CMD-99999"]);

        Assert.Equal((today.Lane, today.Reason), (found[today.Order.Number].Key, found[today.Order.Number].Reason));
        Assert.Equal((true, "maine", "Intrată după 16:00 → planul de mâine"), (found[late].IsTomorrow, found[late].Key, found[late].Reason));
        Assert.Equal(
            ((Method?)Method.Curierat, "platforma", "Platformă curierat", "Mutată manual"),
            (found[Old].Method, found[Old].Key, found[Old].Label, found[Old].Reason));
        Assert.Equal((false, (string?)null, "Planul zilei nu a fost confirmat"), (found["CMD-99999"].IsKnown, found["CMD-99999"].Key, found["CMD-99999"].Reason));
    }

    [Fact]
    public async Task TodaysPlanWinsOverAnOldConfirmation()
    {
        var day = await core.Service().PlanAsync();
        var today = day.Plan.Orders[0];
        var other = today.Lane == "curier" ? "platforma" : "curier";
        await Confirm(today.Order.Number, other, "confirmare veche");

        Assert.Equal(today.Lane, (await Lookup().FindAsync(day, [today.Order.Number]))[today.Order.Number].Key);
        Assert.DoesNotContain(today.Order.Number, await Lookup().NumbersWithAsync(day, other));
    }

    [Fact]
    public async Task FilterByMethodOrTomorrow()
    {
        var day = await core.Service().PlanAsync();
        await Confirm(Old, "platforma", "Mutată manual");

        var platforma = await Lookup().NumbersWithAsync(day, "platforma");
        Assert.Equal(day.Plan.NumbersIn("platforma"), platforma.SkipLast(1)); // întâi planul de azi
        Assert.Equal(Old, platforma[^1]);                                     // apoi cele confirmate

        Assert.Equal(day.Tomorrow.Select(o => o.Number), await Lookup().NumbersWithAsync(day, OrderTransport.TomorrowKey));
        Assert.Empty(await Lookup().NumbersWithAsync(day, "xyz"));
    }

    private TransportLookup Lookup() => new(core.Plans);

    /// <summary>O zi trecută, confirmată, cu o singură comandă, în coloana dată („flota”, „platforma” …).</summary>
    private async Task Confirm(string number, string lane, string reason)
    {
        var method = Method.TryFrom(lane) ?? Method.Curierat;
        var confirmed = new PlannedOrder(
            Order: (await core.Orders.FindAsync(number))!,
            Method: method,
            Carrier: method == Method.Curierat ? new Carrier(lane, lane, 0) : null,
            Reason: reason,
            Km: 0,
            Big: false,
            Manual: true,
            PinnedVehicle: null,
            VehicleId: null,
            Stop: null,
            OnTheWay: false,
            Detour: null,
            Cost: 0);
        await core.Plans.SaveSnapshotAsync(new DateOnly(2026, 11, 12), RomanianClock.At(new DateTime(2026, 11, 12, 18, 40, 0)), [confirmed]);
    }
}
