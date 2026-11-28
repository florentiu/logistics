using Logistics.Domain.Fleet;
using Logistics.Domain.Loading;
using Logistics.Web.Planning;

namespace Logistics.Web.Loading;

/// <summary>
/// Ce desenează încărcarea 3D a unei mașini: duba, cu spațiul de încărcare (cm) și numărul ei, firma scrisă pe ea
/// și comenzile în ordinea încărcării (ultima oprire întâi), cu coletele lor. Coletele le așază pagina.
/// </summary>
public sealed record LoadSceneResponse(VehicleResponse Vehicle, string Company, IReadOnlyList<LoadSceneOrder> Orders)
{
    public static LoadSceneResponse From(Load load, Vehicle vehicle, string company) => new(
        VehicleResponse.From(vehicle),
        company,
        [.. load.Orders.Select(o => new LoadSceneOrder(o.Order.Number, o.Stop, [.. o.Order.Packages.Select(p => new ParcelSize(p.L, p.W, p.H))]))]);
}

/// <summary>O comandă a încărcăturii: numărul, a câta oprire e și coletele.</summary>
public sealed record LoadSceneOrder(string Number, int? Stop, IReadOnlyList<ParcelSize> Parcels);

/// <summary>Laturile unui colet, în cm.</summary>
public sealed record ParcelSize(int L, int W, int H);
