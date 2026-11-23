using System.Text.Json;
using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Istoricul acțiunilor, în memorie: cine a făcut ce, când, și ce s-a schimbat (scris în
/// momentul acțiunii).
/// </summary>
public sealed class HistoryTest
{
    [Fact]
    public async Task EveryMoveKeepsWhoWhenAndFromWhereToWhere()
    {
        var core = new InMemoryDomain();
        var service = core.Service();
        var order = (await service.PlanAsync()).Plan.Orders[0].Order.Number;
        var plate = (await service.FleetAsync())[1].Plate; // v2

        await service.MoveAsync([order], MoveTarget.ToVehicle("v2"));
        await service.MoveAsync([order], MoveTarget.ToVehicle("v2")); // e deja acolo: nimic nou
        await service.MoveAsync([order], MoveTarget.ToCarrier("curier"));
        await service.MoveAsync([order], MoveTarget.ToMethod(Method.Flota));
        await service.MoveAsync([order], null);

        var entries = core.History.All;
        Assert.Equal(
            [$"Propunerea automată → Mașina {plate}", $"Mașina {plate} → Curier", "Curier → Flota proprie", "Flota proprie → Propunerea automată"],
            entries.Select(e => e.Description()));

        var first = entries[0];
        Assert.Equal(
            (HistoryAction.PlanMove, order, RomanianClock.At(TestData.Now), (int?)7, "Ana Test"),
            (first.Action, first.Subject, first.At, first.Actor.Id, first.Actor.Name));
        Assert.Equal((JsonValueKind.Null, "vehicle:v2"), (first.Details.GetProperty("from").ValueKind, first.Details.GetProperty("to").GetString()));
    }

    [Fact]
    public async Task ConfirmingAndClearingAreKeptForTheDay()
    {
        var core = new InMemoryDomain();
        var service = core.Service();
        var open = (await service.PlanAsync()).Plan.Numbers(Method.Neplanificat);

        await service.ClearMovesAsync(); // nu era nicio mutare: nimic de ținut minte
        await Assert.ThrowsAsync<DomainException>(() => service.ConfirmAsync()); // confirmarea refuzată nu rămâne în istoric
        Assert.Empty(core.History.All);

        await service.MoveAsync(open, MoveTarget.ToCarrier("curier"));
        var day = await service.ConfirmAsync();
        await service.ClearMovesAsync();

        var (confirmed, shipments, cleared) = (core.History.All[open.Count], core.History.All[open.Count + 1], core.History.All[open.Count + 2]);
        var trips = day.Plan.Trips.Count(t => !t.IsEmpty);
        var couriers = day.Plan.Orders.Count(o => o.Is(Method.Curierat));

        Assert.Equal((HistoryAction.PlanConfirmed, "2026-11-18"), (confirmed.Action, confirmed.Subject));
        JsonAssert.Equal(new JsonObject { ["orders"] = day.Plan.Orders.Count, ["trips"] = trips }, JsonNode.Parse(confirmed.Details.GetRawText()));
        Assert.Equal($"{day.Plan.Orders.Count} comenzi, {trips} curse", confirmed.Description());

        // la confirmare, modulul Expedieri (observator) face câte o expediere pe comandă trimisă prin curierat
        Assert.Equal((HistoryAction.ShipmentsCreated, "2026-11-18"), (shipments.Action, shipments.Subject));
        JsonAssert.Equal(new JsonObject { ["count"] = couriers }, JsonNode.Parse(shipments.Details.GetRawText()));
        Assert.Equal(HistoryAction.PlanMovesCleared, cleared.Action);
        JsonAssert.Equal(new JsonObject { ["count"] = open.Count }, JsonNode.Parse(cleared.Details.GetRawText()));
    }

    [Fact]
    public async Task CorrectionsKeepEachChangedFieldBeforeAndAfter()
    {
        var core = new InMemoryDomain();
        var service = core.Service();
        var labels = core.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders.First(o => o.Order.Parcels >= 2).Order;
        var correction = new Dictionary<string, string> { ["recipient.name"] = "Client Corectat", ["notes"] = "Fragil" };

        await labels.SaveAsync(order.Number, 2, new DateOnly(2026, 11, 19), correction);
        await labels.SaveAsync(order.Number, 2, new DateOnly(2026, 11, 19), correction); // la fel: nimic nou
        await labels.ResetAsync(order.Number, 2, new DateOnly(2026, 11, 19));
        await labels.ResetAsync(order.Number, 2, new DateOnly(2026, 11, 19)); // nu mai e nimic de șters

        Assert.Equal(2, core.History.All.Count);
        var (corrected, reset) = (core.History.All[0], core.History.All[1]);

        Assert.Equal((HistoryAction.LabelCorrected, $"{order.Number}-02"), (corrected.Action, corrected.Subject));
        JsonAssert.Equal(new JsonArray(
            new JsonObject { ["field"] = "recipient.name", ["label"] = "Destinatar", ["level"] = "comanda", ["from"] = order.Client, ["to"] = "Client Corectat" },
            new JsonObject { ["field"] = "notes", ["label"] = "Observații", ["level"] = "colet", ["from"] = "", ["to"] = "Fragil" }),
            JsonNode.Parse(corrected.Details.GetProperty("fields").GetRawText()));
        Assert.Equal($"Destinatar: {order.Client} → Client Corectat (toată comanda); Observații: — → Fragil", corrected.Description());

        Assert.Equal(HistoryAction.LabelReset, reset.Action);
        Assert.Equal($"Destinatar: Client Corectat → {order.Client} (toată comanda); Observații: Fragil → —", reset.Description());
    }

    [Fact]
    public async Task ADayShowsItsOwnActionsNewestFirstAndCanBeSearched()
    {
        var clock = TestClock.At(new DateTime(2026, 11, 18, 23, 59, 59));
        var entries = new InMemoryHistory();
        var history = new HistoryLog(entries, clock, new FixedUser(Actor.System));

        await history.RecordAsync(HistoryAction.PlanMove, "CMD-30001", new JsonObject { ["from_label"] = "Curier", ["to_label"] = "Propunerea automată" });
        clock.MoveTo(new DateTime(2026, 11, 19, 0, 0, 0));
        await history.RecordAsync(HistoryAction.LabelCorrected, "CMD-30002-01");
        clock.MoveTo(new DateTime(2026, 11, 19, 8, 15, 0));
        await history.RecordAsync(HistoryAction.PlanConfirmed, "2026-11-19", new JsonObject { ["orders"] = 1, ["trips"] = 1 });

        Assert.Equal(["CMD-30001"], Subjects(await history.OfDayAsync(new DateOnly(2026, 11, 18))));
        Assert.Equal(["2026-11-19", "CMD-30002-01"], Subjects(await history.OfDayAsync(new DateOnly(2026, 11, 19))));
        Assert.Equal(["CMD-30002-01"], Subjects(await history.OfDayAsync(new DateOnly(2026, 11, 19), "cmd-30002")));

        var confirmed = entries.All[2];
        Assert.Equal(("Sistem", (int?)null, "1 comandă, 1 cursă"), (confirmed.Actor.Name, confirmed.Actor.Id, confirmed.Description()));
        Assert.Equal(RomanianClock.At(new DateTime(2026, 11, 19, 8, 15, 0)), confirmed.At);
    }

    /// <summary>Descrierile fiecărei acțiuni, și pentru detalii lipsă sau ciudate (o listă în loc de obiect).</summary>
    [Theory]
    [InlineData(HistoryAction.PlanMove, "{\"from_label\":\"Propunerea automată\",\"to_label\":\"Mașina B 02 LOG\"}", "Propunerea automată → Mașina B 02 LOG")]
    [InlineData(HistoryAction.PlanMove, "[]", "— → —")]
    [InlineData(HistoryAction.PlanMovesCleared, "{\"count\":1}", "Toate mutările zilei, înapoi la propunerea automată (1 mutare)")]
    [InlineData(HistoryAction.PlanMovesCleared, "{\"count\":3}", "Toate mutările zilei, înapoi la propunerea automată (3 mutări)")]
    [InlineData(HistoryAction.PlanConfirmed, "{\"orders\":12,\"trips\":1}", "12 comenzi, 1 cursă")]
    [InlineData(HistoryAction.LabelCorrected, "{\"fields\":[{\"label\":\"Destinatar\",\"level\":\"comanda\",\"from\":\"Client SRL\",\"to\":\"Client Corectat\"},{\"label\":\"Observații\",\"level\":\"colet\",\"from\":\"\",\"to\":\"Fragil\"}]}", "Destinatar: Client SRL → Client Corectat (toată comanda); Observații: — → Fragil")]
    [InlineData(HistoryAction.LabelReset, "{\"fields\":\"nu e listă\"}", "")]
    [InlineData(HistoryAction.ShipmentsCreated, "{\"count\":4}", "Din planul confirmat: 4 expedieri")]
    [InlineData(HistoryAction.ShipmentBooked, "{\"carrier\":\"Curier\",\"awb\":123456}", "Curier · AWB 123456")]
    [InlineData(HistoryAction.ShipmentStatus, "{\"from\":\"Creată\",\"to\":\"Predată\",\"note\":\"\"}", "Creată → Predată")]
    [InlineData(HistoryAction.ShipmentStatus, "{\"from\":\"Creată\",\"to\":\"Livrată\",\"note\":\"La recepție\"}", "Creată → Livrată · La recepție")]
    [InlineData(HistoryAction.ArrivalCheckedIn, "{\"supplier\":\"Furnizor SRL\",\"plate\":\"B 99 ABC\"}", "Furnizor SRL · B 99 ABC")]
    [InlineData(HistoryAction.ArrivalDocked, "{\"dock\":2,\"plate\":\"B 99 ABC\"}", "Rampa 2 · B 99 ABC")]
    [InlineData(HistoryAction.ArrivalReceived, "{\"lines\":3,\"issues\":[]}", "3 produse · fără diferențe")]
    [InlineData(HistoryAction.ArrivalReceived, "{\"lines\":1,\"issues\":[\"Lipsă 2 buc\",\"Deteriorat 1 buc\"]}", "1 produs · Lipsă 2 buc; Deteriorat 1 buc")]
    [InlineData(HistoryAction.ArrivalDeparted, "{\"plate\":\"B 99 ABC\"}", "B 99 ABC")]
    [InlineData(HistoryAction.ArrivalCancelled, "{\"supplier\":null}", "—")]
    [InlineData(HistoryAction.ArrivalResolved, "{\"note\":\"Refacturat\"}", "Refacturat")]
    [InlineData(HistoryAction.StockPutaway, "{\"name\":\"Cutie\",\"quantity\":2.0,\"unit\":\"buc\",\"to\":\"A-01-02\"}", "Cutie: 2 buc → A-01-02")]
    [InlineData(HistoryAction.StockPutaway, "{\"name\":\"Vopsea\",\"quantity\":2.5,\"unit\":\"l\",\"to\":\"A-01-03\"}", "Vopsea: 2.5 l → A-01-03")]
    [InlineData(HistoryAction.LocationBlocked, "{\"reason\":\"Raft deteriorat\"}", "Raft deteriorat")]
    [InlineData(HistoryAction.LocationUnblocked, "{\"reason\":false}", "Era blocată: —")]
    [InlineData(HistoryAction.PickDone, "{\"lines\":1,\"short\":[]}", "1 produs cules")]
    [InlineData(HistoryAction.PickDone, "{\"lines\":4,\"short\":[\"SKU-1\",\"SKU-2\"]}", "4 produse culese · lipsă: SKU-1, SKU-2")]
    [InlineData(HistoryAction.PickRefilled, "{\"missing\":[]}", "Toată din stoc")]
    [InlineData(HistoryAction.PickRefilled, "{\"missing\":[\"SKU-1\"]}", "Încă lipsă: SKU-1")]
    [InlineData(HistoryAction.PickLoaded, "{\"client\":\"Client SRL\"}", "Client SRL")]
    [InlineData(HistoryAction.LoadDone, "{\"orders\":1,\"parcels\":5,\"plan\":\"2026-11-19\"}", "1 comandă, 5 colete · planul din 19.11.2026")]
    [InlineData(HistoryAction.LoadDone, "{\"orders\":2,\"parcels\":1,\"plan\":\"ieri\"}", "2 comenzi, 1 colet · planul din ieri")]
    public void EachActionDescribesWhatHappened(HistoryAction action, string details, string description)
    {
        var entry = new Entry(DateTimeOffset.UnixEpoch, Actor.System, action, "x", JsonSerializer.Deserialize<JsonElement>(details));

        Assert.Equal(description, entry.Description());
    }

    [Fact]
    public void EveryActionHasAKeyAndATitleAndIsReadBackByItsKey()
    {
        foreach (var action in Enum.GetValues<HistoryAction>())
        {
            Assert.NotEmpty(action.Title);
            Assert.Equal(action, HistoryAction.TryFrom(action.Value));
        }
        Assert.Equal("plan.move", HistoryAction.PlanMove.Value);
        Assert.Null(HistoryAction.TryFrom("scoasă.din.aplicație"));
    }

    private static List<string> Subjects(IEnumerable<Entry> entries) => [.. entries.Select(e => e.Subject)];
}
