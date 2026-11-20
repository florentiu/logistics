using System.Globalization;
using System.Text.Json.Nodes;
using Tms.Geo;
using Tms.Orders;
using Tms.Settings;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Labels;

/// <summary>Codul unui colet: numărul comenzii și al câtelea colet e („CMD-30337-03”).</summary>
public sealed record ParcelCode(string Order, int N)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Order}-{N:00}");
}

/// <summary>Destinatarul de pe foaie: din comandă, cu județul scris întreg. Se poate corecta.</summary>
public sealed record Recipient(string Name, string? Cui, string Street, string City, string County, string? Postal)
{
    public static Recipient Of(Order order) => new(
        Name: order.Client,
        Cui: order.ClientCui,
        Street: Texts.Trim($"{order.Street} {order.StreetNo}"),
        City: order.City,
        County: Locations.CountyNames.GetValueOrDefault(order.County, order.County),
        Postal: order.PostalCode);

    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["cui"] = Cui,
        ["street"] = Street,
        ["city"] = City,
        ["county"] = County,
        ["postal"] = Postal,
    };
}

/// <summary>Expeditorul de pe foaie: firma (din Setări) și localitatea depozitului.</summary>
public sealed record Sender(string Name, string? Cui, string Street, string City, string County)
{
    public static Sender Of(Company company, Depot depot) => new(
        Name: company.Name,
        Cui: company.Cui is "" or "0" ? null : company.Cui,
        Street: Texts.Trim($"{company.Street} {company.Number}"),
        City: depot.Name,
        County: Locations.CountyNames.GetValueOrDefault(depot.County, depot.County));

    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["cui"] = Cui,
        ["street"] = Street,
        ["city"] = City,
        ["county"] = County,
    };
}

/// <summary>
/// Blocul „transport” de pe foaie: cu ce pleacă, mașina și oprirea (flota), UIT-ul sau AWB-ul.
/// Textele de pe foaie se pot corecta; cu ce pleacă, nu.
/// </summary>
/// <param name="Transport">Cu ce pleacă.</param>
/// <param name="Label">Cum scrie pe foaie.</param>
/// <param name="Plate">Mașina, la flotă.</param>
/// <param name="Destination">Capătul cursei, la flotă.</param>
/// <param name="Stop">Automat, a câta oprire e; corectat, ce s-a scris.</param>
/// <param name="Stops">Câte opriri are cursa.</param>
/// <param name="UitRequired">Partida trece de pragul e-Transport.</param>
/// <param name="Uit">Codul UIT, scris de mână.</param>
/// <param name="Awb">AWB-ul, scris de mână.</param>
public sealed record TransportBlock(
    OrderTransport Transport,
    string Label,
    string? Plate,
    string? Destination,
    LabelValue? Stop,
    int? Stops,
    bool UitRequired,
    string Uit = "",
    string Awb = "")
{
    /// <summary>Pleacă cu flota proprie: pe foaie apar oprirea și UIT-ul.</summary>
    public bool IsFleet => Transport.Method == Method.Flota;

    /// <summary>Pleacă printr-un transportator: pe foaie apare AWB-ul.</summary>
    public bool IsCourier => Transport.Method == Method.Curierat;

    public JsonObject ToJson() => new()
    {
        ["method"] = Transport.Key,
        ["label"] = Label,
        ["plate"] = Plate,
        ["destination"] = Destination,
        ["stop"] = Stop?.ToJson(),
        ["stops"] = Stops,
        ["uitRequired"] = UitRequired,
        ["uit"] = Uit,
        ["awb"] = Awb,
    };
}

/// <summary>
/// Ce e în colet. Dimensiunile și greutatea vin din comandă; produsul nu îl știm încă (vine din
/// ERP), așa că până atunci se scrie de mână. Se poate corecta.
/// </summary>
/// <param name="Name">Produsul.</param>
/// <param name="Qty">Cantitatea.</param>
/// <param name="Unit">Unitatea.</param>
/// <param name="Dims">Dimensiunile.</param>
/// <param name="Kg">Automat, din comandă; corectat, ce s-a scris („9,5”).</param>
public sealed record Content(string Name, string Qty, string Unit, string Dims, LabelValue Kg)
{
    public static Content Of(Package package) => new("", "", "", $"{package.L} × {package.W} × {package.H} cm", package.Kg);

    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["qty"] = Qty,
        ["unit"] = Unit,
        ["dims"] = Dims,
        ["kg"] = Kg.ToJson(),
    };
}
