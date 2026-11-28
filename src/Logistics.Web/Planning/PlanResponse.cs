using Logistics.Domain.Geo;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Shared;

namespace Logistics.Web.Planning;

/// <summary>Un colet: laturile (cm) și greutatea (kg).</summary>
public sealed record PackageEntry(int L, int W, int H, double Kg)
{
    public static PackageEntry From(Package package) => new(package.L, package.W, package.H, package.Kg);
}

/// <summary>
/// O comandă (a planului de mâine, aici): numărul, când a intrat (ora României și cum se scrie: „16:04”, „ieri 16:04”), clientul, adresa, liniile
/// din ERP, zona, unde se livrează și coletele (greutatea, volumul, câte, dacă are palet).
/// </summary>
public sealed record PlanOrderEntry(
    string Id,
    DateTimeOffset ReceivedAt,
    string Time,
    string Client,
    string? ClientCui,
    string? Street,
    string? StreetNo,
    string? PostalCode,
    IReadOnlyList<OrderLine> Lines,
    string City,
    string County,
    string Zone,
    double Lat,
    double Lng,
    IReadOnlyList<PackageEntry> Packages,
    double Kg,
    double M3,
    int Parcels,
    bool HasPallet)
{
    public static PlanOrderEntry From(Order order, DateTimeOffset now) => new(
        order.Number,
        RomanianClock.At(order.ReceivedAt),
        order.ReceivedLabel(now),
        order.Client,
        order.ClientCui,
        order.Street,
        order.StreetNo,
        order.PostalCode,
        order.Lines,
        order.City,
        order.County,
        order.Zone,
        order.Point.Lat,
        order.Point.Lng,
        [.. order.Packages.Select(PackageEntry.From)],
        order.Kg,
        order.M3,
        order.Parcels,
        order.HasPallet);
}

/// <summary>
/// O comandă din plan: câmpurile comenzii (ca <see cref="PlanOrderEntry"/>), apoi ce a hotărât planificarea: distanța
/// de la depozit, dacă e mare, dacă a mutat-o dispecerul, mașina (și cea aleasă de dispecer), oprirea, dacă e luată
/// pentru că e pe drum (și ocolul), costul la transportator, coloana (<c>Method</c>: „neplanificat”, „flota” sau
/// cheia transportatorului) și de ce.
/// </summary>
public sealed record PlannedOrderEntry(
    string Id,
    DateTimeOffset ReceivedAt,
    string Time,
    string Client,
    string? ClientCui,
    string? Street,
    string? StreetNo,
    string? PostalCode,
    IReadOnlyList<OrderLine> Lines,
    string City,
    string County,
    string Zone,
    double Lat,
    double Lng,
    IReadOnlyList<PackageEntry> Packages,
    double Kg,
    double M3,
    int Parcels,
    bool HasPallet,
    int Km,
    bool Big,
    bool Manual,
    string? VehicleId,
    string? PinnedVehicle,
    int? Stop,
    bool OnTheWay,
    int? Detour,
    double Cost,
    string Method,
    string Reason)
{
    public static PlannedOrderEntry From(PlannedOrder planned, DateTimeOffset now)
    {
        var order = PlanOrderEntry.From(planned.Order, now);
        return new(
            order.Id,
            order.ReceivedAt,
            order.Time,
            order.Client,
            order.ClientCui,
            order.Street,
            order.StreetNo,
            order.PostalCode,
            order.Lines,
            order.City,
            order.County,
            order.Zone,
            order.Lat,
            order.Lng,
            order.Packages,
            order.Kg,
            order.M3,
            order.Parcels,
            order.HasPallet,
            planned.Km,
            planned.Big,
            planned.Manual,
            planned.VehicleId,
            planned.PinnedVehicle,
            planned.Stop,
            planned.OnTheWay,
            planned.Detour,
            planned.Cost,
            planned.Lane,
            planned.Reason);
    }
}

/// <summary>
/// O cursă a flotei: mașina, opririle în ordine, unde merge (localitatea ultimei opriri), volumul și cât încape, km și
/// minutele dus-întors, costul și dacă e supraîncărcată sau prea lungă.
/// </summary>
public sealed record TripEntry(
    string Id,
    string Plate,
    string Type,
    CargoResponse Cargo,
    string? Driver,
    IReadOnlyList<PlannedOrderEntry> Orders,
    string? Destination,
    double M3,
    double CapacityM3,
    int Km,
    int Minutes,
    double Cost,
    bool OverM3,
    bool OverKm)
{
    public static TripEntry From(Trip trip, DateTimeOffset now)
    {
        var vehicle = VehicleResponse.From(trip.Vehicle);
        return new(
            vehicle.Id,
            vehicle.Plate,
            vehicle.Type,
            vehicle.Cargo,
            vehicle.Driver,
            [.. trip.Stops.Select(stop => PlannedOrderEntry.From(stop, now))],
            trip.Destination,
            trip.M3,
            trip.CapacityM3,
            trip.Km,
            trip.Minutes,
            trip.Cost,
            trip.Overloaded,
            trip.TooLong);
    }
}

/// <summary>Ziua de comenzi a planului: de la ora limită de ieri până la cea de azi.</summary>
public sealed record PlanWindow(DateTimeOffset From, DateTimeOffset To);

/// <summary>Un transportator din Setări: cheia (coloana lui), numele și culoarea din temă.</summary>
public sealed record PlanCarrier(string Id, string Name, int Color);

/// <summary>Din Setări, ce citesc paginile planului: ora limită, sfârșitul planificării, cursa maximă și transportatorii.</summary>
public sealed record PlanSettingsResponse(string Cutoff, string PlanningEnd, double MaxRouteKm, IReadOnlyList<PlanCarrier> Carriers);

/// <summary>Depozitul, de unde pleacă mașinile.</summary>
public sealed record PlanDepot(string Name, double Lat, double Lng);

/// <summary>Totalurile unei coloane: câte comenzi, kg, m³, colete și costul.</summary>
public sealed record LaneTotals(int Count, double Kg, double M3, int Parcels, double Cost);

/// <summary>O zonă: câte comenzi are și câte în fiecare coloană (cheia coloanei → câte).</summary>
public sealed record ZoneTotals(string Id, string Name, int Total, IReadOnlyDictionary<string, int> Lanes);

/// <summary>
/// Planul unei zile: ziua și intervalul comenzilor, ce trebuie din Setări, flota, zonele, când s-a confirmat (null:
/// încă nu), câte mutări a făcut dispecerul, depozitul, comenzile și cursele, totalurile pe coloane și pe zone, dacă
/// distanțele sunt de pe drumuri („reale”) sau estimate și comenzile intrate după ora limită (ale planului de mâine).
/// </summary>
public sealed record PlanResponse(
    DateOnly PlanDate,
    PlanWindow Window,
    PlanSettingsResponse Settings,
    IReadOnlyList<VehicleResponse> Fleet,
    IReadOnlyDictionary<string, string> Zones,
    DateTimeOffset? ConfirmedAt,
    int MovesCount,
    PlanDepot Depot,
    IReadOnlyList<PlannedOrderEntry> Orders,
    IReadOnlyList<TripEntry> Vehicles,
    IReadOnlyDictionary<string, LaneTotals> Totals,
    IReadOnlyList<ZoneTotals> ByZone,
    string Distances,
    IReadOnlyList<PlanOrderEntry> Tomorrow)
{
    public static PlanResponse From(DayPlan day)
    {
        var plan = day.Plan;
        var settings = day.Settings;
        var totals = new OrderedDictionary<string, LaneTotals>();
        foreach (var lane in plan.Lanes)
        {
            var (count, kg, m3, parcels, cost) = plan.TotalsFor(lane);
            totals[lane] = new LaneTotals(count, kg, m3, parcels, cost);
        }

        return new(
            day.Date,
            new PlanWindow(RomanianClock.At(day.From), RomanianClock.At(day.To)),
            new PlanSettingsResponse(
                settings.Cutoff,
                settings.PlanningEnd,
                settings.Rules.MaxRouteKm,
                [.. settings.Rules.Carriers.All.Select(carrier => new PlanCarrier(carrier.Id, carrier.Name, carrier.Color))]),
            [.. day.Fleet.Select(VehicleResponse.From)],
            Locations.Zones,
            day.ConfirmedAt is { } confirmed ? RomanianClock.Of(confirmed) : null,
            day.MovesCount,
            new PlanDepot(plan.Depot.Name, plan.Depot.Point.Lat, plan.Depot.Point.Lng),
            [.. plan.Orders.Select(order => PlannedOrderEntry.From(order, day.Now))],
            [.. plan.Trips.Select(trip => TripEntry.From(trip, day.Now))],
            totals,
            [.. Locations.Zones.Select(zone => new ZoneTotals(
                zone.Key,
                zone.Value,
                plan.Orders.Count(order => order.Order.Zone == zone.Key),
                new OrderedDictionary<string, int>(plan.Lanes.Select(lane => KeyValuePair.Create(lane, plan.Orders.Count(order => order.Order.Zone == zone.Key && order.Lane == lane))))))],
            plan.RealDistances ? "reale" : "estimate",
            [.. day.Tomorrow.Select(order => PlanOrderEntry.From(order, day.Now))]);
    }
}
