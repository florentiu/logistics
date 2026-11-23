using System.Globalization;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Unit;

/// <summary>
/// O sosire de marfă: pașii permiși (poartă → rampă → recepție → plecare), întârzierea,
/// așteptarea la poartă și diferențele de la recepție (lipsă, în plus, deteriorat).
/// </summary>
public sealed class ArrivalTest
{
    [Fact]
    public void TheTruckGoesThroughGateDockReceiptAndDeparture()
    {
        var arrival = NewArrival().CheckIn(" b 214  mkd ", At("09:58"));
        Assert.Equal((ArrivalStatus.AtGate, "B 214 MKD"), (arrival.Status, arrival.Plate));

        arrival = arrival.DockAt(2, At("10:10"));
        Assert.Equal((ArrivalStatus.Unloading, (int?)2), (arrival.Status, arrival.Dock));

        arrival = arrival.Receive(Counts(("SKU-1", 96, 0), ("SKU-2", 30, 0)), At("10:55"));
        Assert.Equal(ArrivalStatus.Received, arrival.Status);
        Assert.Empty(arrival.Issues);
        Assert.False(arrival.HasOpenIssues);

        arrival = arrival.Depart(At("11:10"));
        Assert.Equal(ArrivalStatus.Departed, arrival.Status);
        Assert.Equal(
            ["09:58", "10:10", "10:55", "11:10"],
            new[] { arrival.ArrivedAt, arrival.DockedAt, arrival.ReceivedAt, arrival.DepartedAt }.Select(t => t?.ToString("HH:mm", CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void StepsOnlyFollowEachOther()
    {
        var scheduled = NewArrival();
        var now = At("10:00");
        var steps = new Dictionary<string, Func<object>>
        {
            ["să tragă la rampă"] = () => scheduled.DockAt(1, now),
            ["să fie recepționată"] = () => scheduled.Receive(Counts(), now),
            ["să plece"] = () => scheduled.Depart(now),
            ["să intre pe poartă"] = () => scheduled.CheckIn("B 1 ABC", now).CheckIn("B 1 ABC", now),
            ["să fie anulată"] = () => scheduled.CheckIn("B 1 ABC", now).Cancel(),
            ["numărul de înmatriculare"] = () => scheduled.CheckIn("  ", now),
            ["Lipsește cantitatea"] = () => scheduled.CheckIn("B 1 ABC", now).DockAt(1, now).Receive(Counts(("SKU-1", 1, 0)), now),
            ["cel mult cele primite"] = () => scheduled.CheckIn("B 1 ABC", now).DockAt(1, now).Receive(Counts(("SKU-1", 2, 3), ("SKU-2", 30, 0)), now),
            ["cel mult 3 zecimale"] = () => scheduled.CheckIn("B 1 ABC", now).DockAt(1, now).Receive(Counts(("SKU-1", 1.2345m, 0), ("SKU-2", 30, 0)), now),
            ["nu are niciun produs"] = () => Arrival.Announce("AVZ-0", "X", null, now, 60, 1, null, [], now),
        };

        foreach (var (message, step) in steps)
        {
            var refused = Assert.Throws<InvalidArrivalStepException>(step);
            Assert.Contains(message, refused.Message, StringComparison.Ordinal);
        }
        Assert.Equal(ArrivalStatus.Cancelled, scheduled.Cancel().Status);
    }

    [Fact]
    public void LatenessAndWaitingAtTheGate()
    {
        var arrival = NewArrival(); // programat la 10:00
        Assert.Equal(0, arrival.MinutesLate(At("09:50")));
        Assert.Equal(27, arrival.MinutesLate(At("10:27")));
        Assert.Equal("11:00", arrival.SlotEnd.ToString("HH:mm", CultureInfo.InvariantCulture));

        var atGate = arrival.CheckIn("B 1 ABC", At("10:30"));
        Assert.Equal(0, atGate.MinutesLate(At("11:00")));  // a sosit: nu mai întârzie
        Assert.Equal(40, atGate.MinutesAtGate(At("11:10")));
        Assert.Equal(0, atGate.DockAt(1, At("11:15")).MinutesAtGate(At("11:30"))); // la rampă: nu mai așteaptă
    }

    [Fact]
    public void DifferencesAreFoundAndResolvedWithANote()
    {
        var received = NewArrival().CheckIn("B 1 ABC", At("10:00")).DockAt(1, At("10:05"))
            .Receive(Counts(("SKU-1", 90, 2), ("SKU-2", 32, 0)), At("10:50"));

        Assert.Equal(["lipsă 6 BUC, deteriorat 2 BUC", "în plus 2 BUC"], received.Issues.Select(l => l.Issue()));
        Assert.True(received.HasOpenIssues);

        var empty = Assert.Throws<InvalidArrivalStepException>(() => received.Resolve(" ", At("12:00")));
        Assert.Contains("Scrie pe scurt", empty.Message, StringComparison.Ordinal);
        var tooLong = Assert.Throws<InvalidArrivalStepException>(() => received.Resolve(new string('a', Arrival.ResolutionMaxLength + 1), At("12:00")));
        Assert.Contains("cel mult 200 de caractere", tooLong.Message, StringComparison.Ordinal);

        var resolved = received.Resolve("Furnizorul trimite diferența", At("12:00"));
        Assert.False(resolved.HasOpenIssues);
        Assert.Equal("Furnizorul trimite diferența", resolved.Resolution);
        Assert.Throws<InvalidArrivalStepException>(() => resolved.Resolve("din nou", At("12:01")));
    }

    private static Arrival NewArrival() => Arrival.Announce(
        "AVZ-7781",
        "Textil Prod SRL",
        "18216962",
        At("10:00"),
        60,
        2,
        null,
        [new ArrivalLine("SKU-1", "Tricouri din bumbac", "BUC", 96), new ArrivalLine("SKU-2", "Prosoape din bumbac", "BUC", 30)],
        At("08:00").AddDays(-1));

    private static DateTimeOffset At(string time) =>
        RomanianClock.At(DateTime.ParseExact($"2026-11-18 {time}", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));

    private static Dictionary<string, LineCount> Counts(params (string Code, decimal Received, decimal Damaged)[] counts) =>
        counts.ToDictionary(c => c.Code, c => new LineCount(c.Received, c.Damaged));
}
