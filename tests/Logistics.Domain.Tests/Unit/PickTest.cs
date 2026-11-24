using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;

namespace Logistics.Tests.Unit;

/// <summary>
/// Ordinea rândurilor unei liste de culegere: cea a traseului ales în simulare (fiecare rând o
/// dată), păstrată la cules și uitată la o completare din stoc (care aduce rânduri noi).
/// </summary>
public sealed class PickTest
{
    private static readonly DateTimeOffset At = RomanianClock.At(new DateTime(2026, 11, 18, 12, 0, 0));

    private static Pick List() => Pick.Prepare("CMD-1", "Client", [
        new PickLine("SKU-1", "Tricouri", "BUC", 6, "A-01-1"),
        new PickLine("SKU-2", "Prosoape", "BUC", 5, null),
        new PickLine("SKU-3", "Șosete", "PER", 2, "C-04-2"),
    ], At);

    [Fact]
    public void TheLinesFollowTheChosenRoute()
    {
        var routed = List().Reorder([2, 0, 1]);

        Assert.True(routed.Routed);
        Assert.Equal(["C-04-2", "A-01-1", null], routed.Lines.Select(line => line.Location));
        Assert.False(List().Routed);

        // la cules, pozițiile sunt cele din ordinea nouă, iar ordinea rămâne
        var picked = routed.Collect(new Dictionary<int, decimal> { [0] = 1 }, "Ana", At);
        Assert.Equal([1m, 6m, 0m], picked.Lines.Select(line => line.Picked ?? -1));
        Assert.True(picked.Routed);

        // o completare din stoc aduce rânduri noi: ordinea lor e din nou a planului
        Assert.False(routed.Refilled(routed.Lines).Routed);
    }

    [Theory]
    [InlineData(new[] { 0, 1 })]
    [InlineData(new[] { 0, 1, 1 })]
    [InlineData(new[] { 0, 1, 3 })]
    [InlineData(new[] { -1, 1, 2 })]
    [InlineData(new[] { 0, 1, 2, 0 })]
    public void EveryLineComesOnce(int[] order)
    {
        var refused = Assert.Throws<InvalidStockMoveException>(() => List().Reorder(order));
        Assert.Equal("Ordinea trebuie să cuprindă fiecare rând al listei o singură dată (3 rânduri).", refused.Message);
    }

    [Fact]
    public void APickedListKeepsItsOrder()
    {
        var picked = List().Collect(new Dictionary<int, decimal>(), "Ana", At);

        var refused = Assert.Throws<InvalidStockMoveException>(() => picked.Reorder([2, 0, 1]));
        Assert.Equal($"Comanda CMD-1 e „{PickStatus.Picked.Title}”: ordinea culegerii nu se mai schimbă.", refused.Message);
    }
}
