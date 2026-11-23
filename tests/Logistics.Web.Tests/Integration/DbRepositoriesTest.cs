using System.Text.Json;
using Logistics.Domain.History;
using Logistics.Domain.Labels;
using Logistics.Domain.Planning;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Infrastructure.History;
using Logistics.Infrastructure.Labels;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Shipping;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Repository-urile pe baza de test: dau obiecte, scriu rândurile cum le așteaptă
/// tabelele, iar ce nu se mai poate citi (rânduri vechi sau stricate) lasă deoparte.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class DbRepositoriesTest(TestDatabase database) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MovesComeBackAsTargetsAndUnreadableOnesAreSkipped()
    {
        var plans = new DbPlanRepository(database.Context);
        await plans.SaveMoveAsync("CMD-1", MoveTarget.ToVehicle("v2"), At("2026-11-18 16:30:00"));
        await database.ChangeAsync(db =>
        {
            db.OrderMoves.Add(new OrderMoveRow { OrderNumber = "CMD-2", Target = "Drum vechi!", MovedAt = At("2026-11-18 16:31:00") });

            return Task.CompletedTask;
        });

        var moves = await plans.MovesAsync();

        Assert.Equal(["CMD-1"], moves.Keys);
        Assert.Equal((Method.Flota, "v2"), (moves["CMD-1"].Method, moves["CMD-1"].VehicleId));
        Assert.Equal(
            """[{"target":"vehicle:v2","moved_at":"2026-11-18 16:30:00"}]""",
            (await database.RowsAsync(db => db.OrderMoves.Where(move => move.OrderNumber == "CMD-1").Select(move => new { move.Target, move.MovedAt }))).ToJsonString());
    }

    [Fact]
    public async Task ConfirmedDayIsReadBackAsTransports()
    {
        await database.LoadFixtureAsync();
        var core = new DbDomain(database.Context);
        var day = await core.Service().PlanAsync();
        var plans = core.Plans;
        var first = day.Plan.Orders[0];

        await plans.SaveSnapshotAsync(day.Date, At("2026-11-18 18:40:00"), day.Plan.Orders);
        // un plan vechi, cu un transportator scos între timp din Setări
        var old = new DateOnly(2026, 11, 10);
        await database.ChangeAsync(db =>
        {
            db.Plans.Add(new PlanRow { PlanDate = old, ConfirmedAt = At("2026-11-10 18:00:00") });
            db.PlanItems.Add(new PlanItemRow { PlanDate = old, Position = 1, OrderNumber = "CMD-VECHE", Method = "Metodă veche!", Reason = "—" });

            return Task.CompletedTask;
        });

        Assert.Equal(At("2026-11-18 18:40:00"), await plans.ConfirmedAtAsync(day.Date));
        Assert.Null(await plans.ConfirmedAtAsync(new DateOnly(2026, 11, 17)));

        var found = await plans.ConfirmedLanesAsync([first.Order.Number, "CMD-VECHE"]);
        Assert.Equal([first.Order.Number], found.Keys); // transportatorul care nu mai există se lasă deoparte
        Assert.Equal(new ConfirmedLane(first.Lane, first.Reason), found[first.Order.Number]);

        Assert.Equal(day.Plan.NumbersIn("curier"), await plans.ConfirmedNumbersInAsync("curier"));
        Assert.Equal(day.Plan.Orders.Count, await database.QueryAsync(db => db.PlanItems.CountAsync(item => item.PlanDate == day.Date)));
    }

    [Fact]
    public async Task CorrectionsKeepOnlyFieldsThatStillExist()
    {
        var overrides = new DbLabelOverrideRepository(database.Context);
        await overrides.InsertAsync(
            "CMD-1",
            CorrectedFields.Of(new Dictionary<string, string> { ["recipient.name"] = "Ana Pop", ["camp-necunoscut"] = "x" }),
            At("2026-11-18 10:00:00"));
        await database.ChangeAsync(db =>
        {
            db.LabelOverrides.Add(new LabelOverrideRow { Key = "CMD-2", Fields = """{"notes":"Fragil","camp-vechi":"x"}""", UpdatedAt = At("2026-11-01 10:00:00") });

            return Task.CompletedTask;
        });

        var found = await overrides.FindAsync(["CMD-1", "CMD-2", "CMD-3"]);

        Assert.Equal(["CMD-1", "CMD-2"], found.Keys);
        Assert.Equal([KeyValuePair.Create("recipient.name", "Ana Pop")], found["CMD-1"].Values);
        Assert.Equal([KeyValuePair.Create("notes", "Fragil")], found["CMD-2"].Values);
        Assert.Equal("""{"recipient.name":"Ana Pop"}""", await database.QueryAsync(db => db.LabelOverrides.Where(label => label.Key == "CMD-1").Select(label => label.Fields).SingleAsync()));
    }

    [Fact]
    public async Task HistoryKeepsTheNameOfThenAndSkipsActionsThatNoLongerExist()
    {
        var history = new DbHistoryRepository(database.Context);
        var ana = new Actor(3, "Ana Test");
        await history.AddAsync(new Entry(At("2026-11-18 09:00:00"), ana, HistoryAction.PlanMove, "CMD-1", Details("""{"from_label":"Curier","to_label":"Mașina B 02 LOG"}""")));
        await history.AddAsync(new Entry(At("2026-11-18 09:30:00"), Actor.System, HistoryAction.LabelReset, "CMD-10-02", Details("""{"fields":[]}""")));
        await history.AddAsync(new Entry(At("2026-11-18 23:59:59"), ana, HistoryAction.PlanConfirmed, "2026-11-18", Details("""{"orders":2,"trips":1}""")));
        await history.AddAsync(new Entry(At("2026-11-19 00:00:00"), ana, HistoryAction.PlanMovesCleared, "2026-11-19", Details("""{"count":1}""")));
        await database.ChangeAsync(db =>
        {
            db.History.Add(new HistoryRow { At = At("2026-11-18 10:00:00"), UserId = 3, UserName = "Ana Test", Action = "actiune.veche", Subject = "CMD-1", Details = "{}" });

            return Task.CompletedTask;
        });
        await database.ChangeAsync(db => db.Users.Where(user => user.Id == 3).ExecuteDeleteAsync()); // contul poate dispărea; istoricul rămâne

        var day = await history.BetweenAsync(At("2026-11-18 00:00:00"), At("2026-11-19 00:00:00"));
        static IEnumerable<string> Subjects(IEnumerable<Entry> found) => found.Select(e => e.Subject);

        Assert.Equal(["2026-11-18", "CMD-10-02", "CMD-1"], Subjects(day)); // cele mai noi întâi, fără acțiunea veche
        Assert.Equal((3, "Ana Test", "Curier → Mașina B 02 LOG"), (day[2].Actor.Id, day[2].Actor.Name, day[2].Description()));
        Assert.Equal(((int?)null, "Sistem"), (day[1].Actor.Id, day[1].Actor.Name));
        Assert.Equal(["CMD-10-02", "CMD-1"], Subjects(await history.BetweenAsync(At("2026-11-18 00:00:00"), At("2026-11-18 23:00:00"), "cmd-1")));
        Assert.Empty(await history.BetweenAsync(At("2026-11-18 00:00:00"), At("2026-11-18 23:00:00"), "%"));
        Assert.Equal(
            """{"from_label":"Curier","to_label":"Mașina B 02 LOG"}""",
            await database.QueryAsync(db => db.History.Where(row => row.Subject == "CMD-1" && row.Action == "plan.move").Select(row => row.Details).SingleAsync()));
    }

    [Fact]
    public async Task ShipmentsComeBackWithTheirStepsAndCancelledOnesAreNotActive()
    {
        var repo = new DbShipmentRepository(database.Context);
        var at = At("2026-11-18 19:00:00");
        var planDate = new DateOnly(2026, 11, 18);
        var a = await repo.SaveAsync(Shipment.Ready("CMD-1", planDate, "curier", 2, at));
        var b = await repo.SaveAsync(Shipment.Ready("CMD-2", planDate, "platforma", 1, at));
        a = await repo.SaveAsync(a.Book("awb-777", at.AddHours(1)));
        await repo.SaveAsync(b.MoveTo(ShipmentStatus.Cancelled, at));
        await repo.AddEventAsync(a.Id!.Value, new ShipmentEvent(at, ShipmentStatus.Ready, "Din planul confirmat", ShipmentEventSource.Plan));
        await repo.AddEventAsync(a.Id!.Value, new ShipmentEvent(at.AddHours(1), ShipmentStatus.Booked, "AWB AWB-777"));
        await database.ChangeAsync(db =>
        {
            db.Shipments.Add(new ShipmentRow
            {
                OrderNumber = "CMD-3", PlanDate = planDate, CarrierId = "curier", Status = "stare-veche", Parcels = 1, CreatedAt = at, UpdatedAt = at, Version = 1,
            });

            return Task.CompletedTask;
        });

        var found = (await repo.FindAsync(a.Id!.Value))!;
        Assert.Equal(
            ("CMD-1", "curier", ShipmentStatus.Booked, "AWB-777", 2, planDate, At("2026-11-18 20:00:00")),
            (found.OrderNumber, found.CarrierId, found.Status, found.Awb, found.Parcels, found.PlanDate, found.UpdatedAt));
        Assert.Equal(["CMD-1"], (await repo.ActiveForAsync(["CMD-1", "CMD-2", "CMD-3"])).Keys); // anulata și starea veche nu sunt active
        // doar stările cunoscute: un rând cu o stare pe care aplicația n-o cunoaște („stare-veche”) nu se numără
        Assert.Equal(
            new Dictionary<ShipmentStatus, int> { [ShipmentStatus.Booked] = 1, [ShipmentStatus.Cancelled] = 1 },
            await repo.CountsAsync());
        Assert.Equal(
            [(ShipmentStatus.Ready, ShipmentEventSource.Plan), (ShipmentStatus.Booked, ShipmentEventSource.Manual)],
            (await repo.EventsAsync(a.Id!.Value)).Select(e => (e.Status, e.Source)));
    }

    [Fact]
    public async Task AShipmentKeepsItsCarrierRequestAndRefusesAnOlderVersion()
    {
        var repo = new DbShipmentRepository(database.Context);
        var at = At("2026-11-18 19:00:00");
        var made = await repo.SaveAsync(Shipment.Ready("CMD-1", new DateOnly(2026, 11, 18), "curier", 2, at));
        var asked = await repo.SaveAsync(made.Asked(CarrierRequestKind.Book, "Ana Test", at.AddMinutes(5)).Unanswered(at.AddMinutes(6)));
        Assert.Equal((1, 2), (made.Version, asked.Version));

        var found = (await repo.FindAsync(made.Id!.Value))!;
        Assert.Equal(new CarrierRequest(CarrierRequestKind.Book, At("2026-11-18 19:05:00"), "Ana Test", Unknown: true), found.Pending);
        Assert.Equal(2, found.Version);

        // cine a citit-o înainte de cerere nu mai poate salva peste ea
        await Assert.ThrowsAsync<ConcurrentChangeException>(() => repo.SaveAsync(made.MoveTo(ShipmentStatus.Cancelled, at.AddMinutes(7))));
        Assert.Equal((ShipmentStatus.Ready, CarrierRequestKind.Book), ((await repo.FindAsync(made.Id.Value))!.Status, (await repo.FindAsync(made.Id.Value))!.Pending?.Kind));

        var settled = await repo.SaveAsync(found.Settled(at.AddMinutes(8)));
        Assert.Null((await repo.FindAsync(settled.Id!.Value))!.Pending);
    }

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));

    private static JsonElement Details(string json) => JsonSerializer.Deserialize<JsonElement>(json);
}
