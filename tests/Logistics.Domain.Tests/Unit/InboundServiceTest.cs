using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Pașii sosirilor, în memorie: rampele (doar ale depozitului, una ocupată nu primește alt
/// camion) și istoricul fiecărui pas, pe numele celui care l-a făcut.
/// </summary>
public sealed class InboundServiceTest
{
    private readonly InMemoryArrivals arrivals = new();
    private readonly InMemoryHistory history = new();
    private readonly InboundService inbound;

    public InboundServiceTest()
    {
        var clock = TestClock.At(new DateTime(2026, 11, 18, 10, 0, 0));
        inbound = new InboundService(
            arrivals,
            new TwoDocks(),
            new InMemoryUnitOfWork(),
            new HistoryLog(history, clock, new FixedUser(new Actor(7, "Ana Test"))),
            clock,
            InboundRules.Defaults);
    }

    [Fact]
    public async Task ADockOutsideTheDepotOrAlreadyTakenIsRefused()
    {
        var first = await AtGate("AVZ-1");
        var second = await AtGate("AVZ-2");

        await Refused("Depozitul nu are rampa 3.", () => inbound.DockAsync(first, 3));
        await inbound.DockAsync(first, 1);
        await Refused("La rampa 1 se descarcă AVZ-1", () => inbound.DockAsync(second, 1));
        Assert.Equal(2, (await inbound.DockAsync(second, 2)).Dock);

        await inbound.ReceiveAsync(first, new Dictionary<string, LineCount> { ["SKU-1"] = new(10, 0) });
        await inbound.DepartAsync(first);
        var third = await AtGate("AVZ-3");
        Assert.Equal(1, (await inbound.DockAsync(third, 1)).Dock); // rampa se eliberează la recepție

        await Assert.ThrowsAsync<ArrivalNotFoundException>(() => inbound.DepartAsync(99));
    }

    [Fact]
    public async Task EveryStepIsInTheHistoryUnderTheArrivalNumber()
    {
        var id = await AtGate("AVZ-7781");
        await inbound.DockAsync(id, 2);
        await inbound.ReceiveAsync(id, new Dictionary<string, LineCount> { ["SKU-1"] = new(8, 1) });
        await inbound.DepartAsync(id);
        await inbound.ResolveAsync(id, "Notă de credit în ERP");

        var entries = history.All.Where(e => e.Subject == "AVZ-7781").ToList();
        Assert.Equal(
            [HistoryAction.ArrivalCheckedIn, HistoryAction.ArrivalDocked, HistoryAction.ArrivalReceived, HistoryAction.ArrivalDeparted, HistoryAction.ArrivalResolved],
            entries.Select(e => e.Action));
        Assert.Equal(
            ["Textil Prod SRL · B 214 MKD", "Rampa 2 · B 214 MKD", "1 produs · Tricouri: lipsă 2 BUC, deteriorat 1 BUC", "B 214 MKD", "Notă de credit în ERP"],
            entries.Select(e => e.Description()));
        Assert.Equal("Ana Test", entries[0].Actor.Name);
    }

    private async Task<int> AtGate(string number)
    {
        var arrival = await arrivals.SaveAsync(Arrival.Announce(
            number,
            "Textil Prod SRL",
            null,
            RomanianClock.At(new DateTime(2026, 11, 18, 10, 0, 0)),
            60,
            1,
            null,
            [new ArrivalLine("SKU-1", "Tricouri", "BUC", 10)],
            RomanianClock.At(new DateTime(2026, 11, 17, 15, 0, 0))));

        return (await inbound.CheckInAsync(arrival.Id!.Value, "B 214 MKD")).Id!.Value;
    }

    private static async Task Refused(string message, Func<Task> step)
    {
        var refused = await Assert.ThrowsAsync<InvalidArrivalStepException>(step);
        Assert.Contains(message, refused.Message, StringComparison.Ordinal);
    }

    // depozitul are rampele 1 și 2
    private sealed class TwoDocks : IDocks
    {
        public Task<IReadOnlyList<int>> NumbersAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<int>>([1, 2]);
    }
}
