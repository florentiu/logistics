using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Planning;

/// <summary>
/// Ce a hotărât planificarea pentru comenzile unei zile: pe unde pleacă fiecare comandă și
/// cursele flotei. Îl face <see cref="Planner"/>; după aceea doar se citește.
/// </summary>
/// <param name="depot">Depozitul.</param>
/// <param name="orders">Comenzile, în ordinea primirii.</param>
/// <param name="trips">Câte o cursă pe mașină, în ordinea din flotă.</param>
/// <param name="realDistances">Distanțele vin de la serverul de rutare.</param>
/// <param name="lanes">Coloanele: neplanificat, flota, apoi transportatorii.</param>
public sealed class Plan(
    Depot depot,
    IReadOnlyList<PlannedOrder> orders,
    IReadOnlyList<Trip> trips,
    bool realDistances,
    IReadOnlyList<string> lanes)
{
    public Depot Depot { get; } = depot;

    public IReadOnlyList<PlannedOrder> Orders { get; } = orders;

    public IReadOnlyList<Trip> Trips { get; } = trips;

    public bool RealDistances { get; } = realDistances;

    public IReadOnlyList<string> Lanes { get; } = lanes;

    public PlannedOrder? Order(string number) => Orders.FirstOrDefault(o => o.Order.Number == number);

    public Trip? Trip(string vehicleId) => Trips.FirstOrDefault(t => t.Vehicle.Id == vehicleId);

    public IReadOnlyList<PlannedOrder> OrdersWith(Method method) => [.. Orders.Where(o => o.Is(method))];

    /// <summary>Comenzile dintr-o coloană („flota”, „platforma” …).</summary>
    public IReadOnlyList<PlannedOrder> OrdersIn(string lane) => [.. Orders.Where(o => o.Lane == lane)];

    public IReadOnlyList<string> NumbersIn(string lane) => [.. OrdersIn(lane).Select(o => o.Order.Number)];

    /// <summary>Cursele încărcate peste volumul util.</summary>
    public IReadOnlyList<Trip> OverloadedTrips() => [.. Trips.Where(t => t.Overloaded)];

    public IReadOnlyList<string> Numbers(Method method) => [.. OrdersWith(method).Select(o => o.Order.Number)];

    /// <summary>Totalurile unei coloane de planificare.</summary>
    public (int Count, double Kg, double M3, int Parcels, double Cost) TotalsFor(string lane)
    {
        var orders = OrdersIn(lane);
        var cost = lane == Method.Flota.Value ? Trips.Sum(t => t.Cost) : orders.Sum(o => o.Cost);

        return (orders.Count, orders.Sum(o => o.Order.Kg), orders.Sum(o => o.Order.M3), orders.Sum(o => o.Order.Parcels), cost);
    }
}
