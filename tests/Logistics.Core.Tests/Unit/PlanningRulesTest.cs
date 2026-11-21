using Logistics.Orders;
using Logistics.Settings;
using static Logistics.Tests.Support.TestOrders;

namespace Logistics.Tests.Unit;

/// <summary>Pragurile din Setări (cu valorile implicite).</summary>
public sealed class PlanningRulesTest
{
    [Fact]
    public void BigMeansManyBoxesLotsOfVolumeOrAPallet()
    {
        var rules = CompanySettings.Defaults().Rules; // de la 8 cutii sau de la 0,6 m³

        Assert.False(rules.IsBig(Order("A", "Brașov", boxes: 6)));                              // 0,576 m³
        Assert.True(rules.IsBig(Order("B", "Brașov", boxes: 8)));
        Assert.True(rules.IsBig(Order("C", "Brașov", package: new Package(100, 100, 60, 20))));  // 0,6 m³
        Assert.True(rules.IsBig(Order("D", "Brașov", package: new Package(120, 80, 30, 50))));   // palet
    }

    [Fact]
    public void SmallOrdersFollowTheZoneSetting()
    {
        var rules = CompanySettings.Defaults().Rules;

        Assert.Equal("curier", rules.SmallCarrierFor("dobrogea").Id);
        Assert.Equal("platforma", rules.SmallCarrierFor("transilvania").Id);
        Assert.Equal("platforma", rules.SmallCarrierFor("zona-necunoscuta").Id); // primul transportator
    }

    [Fact]
    public void CouriersChargePerParcelAndTheFleetPerKm()
    {
        var rules = CompanySettings.Defaults().Rules;
        var order = Order("A", "Constanța", boxes: 3);

        Assert.Equal(54, PlanningRules.ParcelCost(rules.Carriers.Get("platforma"), order));
        Assert.Equal(48, PlanningRules.ParcelCost(rules.Carriers.Get("curier"), order));
        Assert.Null(PlanningRules.ParcelCost(null, order)); // flota: costul e pe km
        Assert.Equal(48, rules.CourierCost(order));          // Dobrogea → curier
    }
}
