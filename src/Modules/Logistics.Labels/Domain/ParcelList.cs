using System.Text.Json.Nodes;
using Logistics.Planning.Domain;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Labels.Domain;

/// <summary>
/// Coletele din planul de azi, grupate pe transport (pagina Foi colete): întâi cursele dubelor,
/// apoi fiecare transportator și ce e neplanificat.
/// </summary>
public sealed class ParcelList(PlanService planning, LabelCorrections corrections)
{
    public async Task<IReadOnlyList<ParcelGroup>> GroupsAsync(CancellationToken cancellationToken = default)
    {
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
        var plan = day.Plan;
        var edited = (await corrections.EditedKeysAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();
        IReadOnlyList<ParcelListOrder> List(IEnumerable<PlannedOrder> orders) => [.. orders.Select(o => ParcelsOf(o, edited))];
        var groups = new List<ParcelGroup>();

        foreach (var trip in plan.Trips.Where(t => !t.IsEmpty))
        {
            groups.Add(new ParcelGroup(MoveTarget.ToVehicle(trip.Vehicle.Id).ToString(), Method.Flota.Value, $"{trip.Vehicle.Plate} → {trip.Destination}", List(trip.Stops)));
        }

        var carriers = day.Settings.Rules.Carriers;
        foreach (var lane in (IEnumerable<string>)[.. carriers.Ids, Method.Neplanificat.Value])
        {
            var orders = plan.OrdersIn(lane);
            if (orders.Count > 0)
            {
                groups.Add(new ParcelGroup(lane, lane, carriers.Find(lane)?.Name ?? Method.Neplanificat.Title, List(orders)));
            }
        }

        return groups;
    }

    /// <summary>O comandă din listă: coletele ei și dacă au corecturi.</summary>
    /// <param name="planned">Comanda din plan.</param>
    /// <param name="edited">Cheile cu corecturi (comenzi și colete).</param>
    private static ParcelListOrder ParcelsOf(PlannedOrder planned, HashSet<string> edited)
    {
        var order = planned.Order;

        return new ParcelListOrder(
            order.Number,
            order.Client,
            order.City,
            order.County,
            planned.Stop,
            [
                .. order.Packages.Select((package, i) =>
                {
                    var code = new ParcelCode(order.Number, i + 1).ToString();

                    return new ParcelListParcel(i + 1, code, $"{package.L}×{package.W}×{package.H} cm", package.Kg, edited.Contains(order.Number) || edited.Contains(code));
                }),
            ]);
    }
}

/// <summary>Un grup din lista coletelor: o cursă, un transportator sau neplanificatele.</summary>
public sealed record ParcelGroup(string Id, string Method, string Title, IReadOnlyList<ParcelListOrder> Orders)
{
    public JsonObject ToJson() => new()
    {
        ["id"] = Id,
        ["method"] = Method,
        ["title"] = Title,
        ["orders"] = new JsonArray([.. Orders.Select(o => (JsonNode?)o.ToJson())]),
    };
}

/// <summary>O comandă din lista coletelor.</summary>
public sealed record ParcelListOrder(string Id, string Client, string City, string County, int? Stop, IReadOnlyList<ParcelListParcel> Parcels)
{
    public JsonObject ToJson() => new()
    {
        ["id"] = Id,
        ["client"] = Client,
        ["city"] = City,
        ["county"] = County,
        ["stop"] = Stop,
        ["parcels"] = new JsonArray([.. Parcels.Select(p => (JsonNode?)p.ToJson())]),
    };
}

/// <summary>Un colet din lista coletelor: codul, dimensiunile, greutatea și dacă are corecturi.</summary>
public sealed record ParcelListParcel(int N, string Code, string Dims, double Kg, bool Edited)
{
    public JsonObject ToJson() => new()
    {
        ["n"] = N,
        ["code"] = Code,
        ["dims"] = Dims,
        ["kg"] = Kg,
        ["edited"] = Edited,
    };
}
