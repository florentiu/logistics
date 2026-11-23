using System.Text.Json;
using Logistics.Domain.Fleet;
using Logistics.Domain.Loading;
using Logistics.Web.Planning;

namespace Logistics.Web.Loading;

/// <summary>
/// Ce desenează încărcarea 3D a unei mașini (<c>Assets/pages/load-3d.js</c>): duba, firma scrisă
/// pe ea și comenzile în ordinea încărcării (ultima oprire întâi), cu coletele lor, în cm.
/// </summary>
/// <param name="Vehicle">Mașina, cu spațiul de încărcare.</param>
/// <param name="Company">Numele firmei, de pe dubă.</param>
/// <param name="Orders">Comenzile, în ordinea încărcării.</param>
public sealed record LoadResponse(VehicleResponse Vehicle, string Company, IReadOnlyList<LoadOrderResponse> Orders)
{
    public static LoadResponse From(Load load, Vehicle vehicle, string company) => new(
        VehicleResponse.From(vehicle),
        company,
        [
            .. load.Orders.Select(o => new LoadOrderResponse(
                o.Order.Number,
                o.Stop ?? 0,
                o.Order.City,
                [.. o.Order.Packages.Select(p => new ParcelResponse(p.L, p.W, p.H))])),
        ]);

    /// <summary>
    /// JSON-ul din pagină. Serializatorul scrie „&lt;” ca secvență Unicode, deci textul nu poate
    /// închide elementul <c>script</c> în care stă.
    /// </summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
}

/// <summary>O comandă a încărcăturii: numărul, a câta oprire e, localitatea și coletele.</summary>
public sealed record LoadOrderResponse(string Id, int Stop, string City, IReadOnlyList<ParcelResponse> Packages);

/// <summary>Un colet, în cm.</summary>
public sealed record ParcelResponse(int L, int W, int H);
