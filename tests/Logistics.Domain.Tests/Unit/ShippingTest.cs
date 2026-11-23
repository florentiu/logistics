using Logistics.Domain.History;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using S = Logistics.Domain.Shipping.ShipmentStatus;

namespace Logistics.Tests.Unit;

/// <summary>
/// Expedierile: se nasc din planul confirmat, primesc AWB-ul și trec prin stări numai pe
/// drumurile permise; fiecare pas rămâne în istoric.
/// </summary>
public sealed class ShippingTest
{
    private readonly InMemoryDomain core = new();

    [Fact]
    public void StatusesMoveOnlyAlongAllowedPaths()
    {
        Assert.Equal([S.Booked, S.Cancelled], S.Ready.Next);
        Assert.True(S.Booked.CanMoveTo(S.InTransit));   // transportatorul poate sări pași
        Assert.True(S.Booked.CanMoveTo(S.Ready));       // AWB anulat
        Assert.False(S.InTransit.CanMoveTo(S.Ready));   // după predare, AWB-ul nu se mai anulează
        Assert.False(S.Ready.CanMoveTo(S.Delivered));   // fără AWB nu pleacă nimic
        foreach (var final in (S[])[S.Delivered, S.Returned, S.Cancelled])
        {
            Assert.True(final.IsFinal, final.Value);
        }
        foreach (var status in Enum.GetValues<S>())
        {
            Assert.DoesNotContain(status, status.Next); // nu trece în ea însăși
            Assert.Equal(status, S.TryFrom(status.Value));
        }
    }

    [Fact]
    public void AShipmentNeedsAnAwbBeforeItLeaves()
    {
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 19, 0, 0));
        var shipment = Shipment.Ready("CMD-1", new DateOnly(2026, 11, 18), "curier", 2, at);

        Refused(() => shipment.MoveTo(S.InTransit, at), "nu se poate trece");
        Refused(() => shipment.MoveTo(S.Booked, at), "odată cu AWB-ul");
        Refused(() => shipment.Book("a b", at), "4–40");

        var booked = shipment.Book(" awb-123456 ", at);
        Assert.Equal((S.Booked, "AWB-123456"), (booked.Status, booked.Awb));
        Refused(() => booked.Book("AWB-2", at), "doar când e „De expediat”");
        Refused(() => booked.Replan("platforma", 2, at), "nu se mai schimbă");
        Assert.Null(booked.MoveTo(S.Ready, at).Awb); // AWB anulat: se poate pune altul
    }

    [Fact]
    public async Task ConfirmingThePlanMakesOneShipmentPerCourierOrderAndFollowsLaterChanges()
    {
        var service = core.Service();
        var open = (await service.PlanAsync()).Plan.Numbers(Method.Neplanificat);
        await service.MoveAsync(open, MoveTarget.ToCarrier("curier"));
        var day = await service.ConfirmAsync();

        var couriers = day.Plan.Orders.Where(o => o.Is(Method.Curierat)).ToList();
        var made = core.Shipments.All;
        Assert.Equal(couriers.Select(o => (o.Order.Number, o.Carrier!.Id, o.Order.Parcels)), made.Select(s => (s.OrderNumber, s.CarrierId, s.Parcels)));
        Assert.All(made, s => Assert.Equal(S.Ready, s.Status));
        Assert.Equal("Din planul confirmat", (await core.Shipments.EventsAsync(made[0].Id!.Value))[0].Note);

        // al doilea: alt transportator; al treilea: pe flotă; apoi confirmare din nou
        await service.MoveAsync([couriers[1].Order.Number], MoveTarget.ToCarrier(couriers[1].Carrier!.Id == "curier" ? "platforma" : "curier"));
        await service.MoveAsync([couriers[2].Order.Number], MoveTarget.ToMethod(Method.Flota));
        await service.ConfirmAsync();

        var after = core.Shipments.All;
        Assert.Equal(couriers.Count, after.Count);                    // nicio expediere în plus
        Assert.NotEqual(couriers[1].Carrier!.Id, after[1].CarrierId); // a urmat planul
        Assert.Equal(S.Cancelled, after[2].Status);                   // a trecut pe flotă
        Assert.Equal("Nu mai pleacă prin curierat", (await core.Shipments.EventsAsync(after[2].Id!.Value))[1].Note);
    }

    [Fact]
    public async Task AwbAndStatusChangesAreKeptWithWhoAndWhen()
    {
        var service = core.Service();
        await service.MoveAsync((await service.PlanAsync()).Plan.Numbers(Method.Neplanificat), MoveTarget.ToCarrier("curier"));
        await service.ConfirmAsync();
        var shipping = core.Shipping(TestClock.At(new DateTime(2026, 11, 19, 9, 30, 0)));
        var carriers = (await service.SettingsAsync()).Rules.Carriers;
        var id = core.Shipments.All[0].Id!.Value;

        await shipping.BookAsync(id, "GLS123456");
        await shipping.ChangeStatusAsync(id, S.InTransit);
        await shipping.ChangeStatusAsync(id, S.Issue, "Adresă greșită");
        await Assert.ThrowsAsync<InvalidTransitionException>(() => shipping.ChangeStatusAsync(id, S.Ready));
        var tooLong = await Assert.ThrowsAsync<InvalidTransitionException>(() => shipping.ChangeStatusAsync(id, S.Delivered, new string('a', ShippingService.NoteMaxLength + 1)));
        Assert.Contains("cel mult 200 de caractere", tooLong.Message, StringComparison.Ordinal);

        Assert.Equal(["ready", "booked", "in_transit", "issue"], (await shipping.EventsAsync(id)).Select(e => e.Status.Value));
        var counts = await shipping.CountsAsync();
        Assert.Equal(1, counts[S.Issue]);
        Assert.Equal(Enum.GetValues<S>(), counts.Keys); // toate stările, și cele goale

        var log = core.History.All.TakeLast(3).ToList();
        Assert.Equal([HistoryAction.ShipmentBooked, HistoryAction.ShipmentStatus, HistoryAction.ShipmentStatus], log.Select(e => e.Action));
        var carrier = carriers.Get(core.Shipments.All[0].CarrierId).Name;
        Assert.Equal([$"{carrier} · AWB GLS123456", "AWB generat → În tranzit", "În tranzit → Problemă · Adresă greșită"], log.Select(e => e.Description()));
        Assert.Equal(("Ana Test", RomanianClock.At(new DateTime(2026, 11, 19, 9, 30, 0))), (log[2].Actor.Name, log[2].At));
    }

    private static void Refused(Func<object> action, string message) =>
        Assert.Contains(message, Assert.Throws<InvalidTransitionException>(action).Message, StringComparison.Ordinal);
}
