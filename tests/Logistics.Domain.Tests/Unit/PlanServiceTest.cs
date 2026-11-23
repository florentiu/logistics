using System.Globalization;
using Logistics.Domain.Planning;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Planul zilei, confirmarea și ceasul, în memorie. Planul întreg e în instantaneele din
/// <c>PlanningSnapshotTest</c>.
/// </summary>
public sealed class PlanServiceTest
{
    private readonly InMemoryDomain core = new();

    [Fact]
    public async Task ConfirmUsesTheClock()
    {
        var service = core.Service();
        var open = (await service.PlanAsync()).Plan.Numbers(Domain.Settings.Transport.Method.Neplanificat);
        Assert.NotEmpty(open);

        var refused = await Assert.ThrowsAsync<DomainException>(() => service.ConfirmAsync());
        Assert.StartsWith($"Mai ai {open.Count}", refused.Message, StringComparison.Ordinal);

        await service.MoveAsync(open, MoveTarget.ToCarrier("curier"));
        var confirmed = await service.ConfirmAsync();

        Assert.Equal(RomanianClock.At(TestData.Now), confirmed.ConfirmedAt);
        Assert.Equal(("curier", "Mutată manual"), (confirmed.Plan.Order(open[0])!.Lane, confirmed.Plan.Order(open[0])!.Reason));

        // o mutare nouă face planul din nou neconfirmat
        await service.MoveAsync([open[0]], null);
        Assert.False((await service.PlanAsync()).IsConfirmed);
    }

    [Fact]
    public async Task PlanIsKeptForTheDayAndFollowsTheClockIntoTheNextOne()
    {
        var clock = TestClock.At(TestData.Now); // 18.11, 17:00
        var service = core.Service(clock);
        var today = await service.PlanAsync();

        clock.MoveTo(new DateTime(2026, 11, 18, 18, 30, 0));
        Assert.Same(today, await service.PlanAsync()); // aceeași zi: nu se calculează din nou

        clock.MoveTo(new DateTime(2026, 11, 19, 9, 0, 0));
        var tomorrow = await service.PlanAsync();
        Assert.Equal(new DateOnly(2026, 11, 19), tomorrow.Date);
        Assert.Equal(
            ("2026-11-18 16:00:00", "2026-11-19 16:00:00"),
            (tomorrow.From.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), tomorrow.To.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
    }
}
