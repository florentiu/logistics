using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Logistics.Fleet.Domain;
using Logistics.Kernel.Geo;
using Logistics.Orders.Domain;
using Logistics.Planning.Domain;
using Logistics.Settings.Domain;
using Logistics.Settings.Domain.Transport;
using Logistics.Tests.Support.InMemory;

namespace Logistics.Tests.Unit;

/// <summary>
/// Planul, odată făcut, doar se citește: cine îl primește (foile, API-ul) nu
/// poate muta o comandă sau schimba o cursă. Se schimbă doar în Planner, prin Assignment și Route.
/// </summary>
public sealed class PlanIsReadOnlyTest
{
    /// <summary>Tot ce ajunge, din DayPlan, la cel care îl primește.</summary>
    private static readonly Type[] PlanGraph =
    [
        typeof(DayPlan), typeof(Plan), typeof(Trip), typeof(PlannedOrder), typeof(Order), typeof(Package),
        typeof(Vehicle), typeof(Point), typeof(CompanySettings), typeof(Company), typeof(Depot), typeof(PlanningRules),
        typeof(Carriers), typeof(Carrier), typeof(OrderTransport),
    ];

    [Fact]
    public void EveryPartOfThePlanIsReadOnly()
    {
        var writable =
            from type in PlanGraph
            from member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance)
            let problem = member switch
            {
                PropertyInfo { SetMethod.IsPublic: true } property when !IsInitOnly(property) => "are set public",
                PropertyInfo property when IsMutableCollection(property.PropertyType) => $"e {property.PropertyType.Name}, care se poate schimba",
                FieldInfo { IsInitOnly: false, IsLiteral: false } => "e un câmp care se poate schimba",
                _ => null,
            }
            where problem is not null
            select $"{type.Name}.{member.Name} {problem}";

        Assert.Empty(writable);
    }

    [Fact]
    public async Task NothingInAFinishedPlanCanBeChanged()
    {
        var day = await new InMemoryDomain().Service().PlanAsync();
        var order = day.Plan.Orders[0];
        var trip = day.Plan.Trips.First(t => !t.IsEmpty);

        IEnumerable[] lists = [day.Plan.Orders, day.Plan.Trips, trip.Stops, order.Order.Packages, day.Plan.Lanes, day.Fleet, day.Tomorrow, day.Settings.Rules.Carriers.All];
        foreach (var list in lists)
        {
            Assert.True(list is not IList { IsReadOnly: false }, $"{list.GetType().Name} se poate schimba");
        }
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)day.Settings.Rules.SmallByZone)["banat"] = "curier");
        Assert.Null(typeof(PlannedOrder).GetMethod("PickUpOnTheWay")); // doar Assignment se mută
    }

    [Fact]
    public async Task TripsAndTheOrderListShareTheSameResults()
    {
        var plan = (await new InMemoryDomain().Service().PlanAsync()).Plan;
        var trip = plan.Trips.First(t => !t.IsEmpty);
        var stop = trip.Stops[0];

        Assert.Same(stop, plan.Order(stop.Order.Number)); // același obiect, nu o copie
        Assert.Equal(trip.Vehicle.Id, stop.VehicleId);
    }

    /// <summary>Un set doar la construire (init, ca la record): <c>with</c> face o copie, nu schimbă planul.</summary>
    private static bool IsInitOnly(PropertyInfo property) =>
        property.SetMethod?.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)) == true;

    private static bool IsMutableCollection(Type type) =>
        type.IsArray
        || typeof(JsonNode).IsAssignableFrom(type)
        || (type.IsGenericType && type.GetGenericTypeDefinition() is var generic
            && (generic == typeof(List<>) || generic == typeof(Dictionary<,>) || generic == typeof(OrderedDictionary<,>)
                || generic == typeof(IList<>) || generic == typeof(IDictionary<,>) || generic == typeof(ICollection<>)));
}
