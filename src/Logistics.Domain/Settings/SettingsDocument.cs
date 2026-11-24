using System.Text.Json;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Settings;

/// <summary>
/// Setările firmei ca document: forma din API și din bază (System.Text.Json, <see cref="Json"/>).
/// Ce lipsește dintr-un document ia valoarea implicită de aici; cheile necunoscute se ignoră. Un
/// număr trimis gol (null) rămâne null, iar <see cref="SettingsValidator"/> îl refuză: un câmp
/// golit în pagină nu devine 0.
/// </summary>
public sealed record SettingsDocument
{
    /// <summary>Cum se scrie și se citește documentul (<see cref="DocumentJson"/>).</summary>
    public static JsonSerializerOptions Json => DocumentJson.Options;

    /// <summary>HH:MM: până la ora asta se primesc comenzile pentru planul zilei.</summary>
    public string Cutoff { get; init; } = "16:00";

    /// <summary>HH:MM: până la ora asta trebuie confirmat planul.</summary>
    public string PlanningEnd { get; init; } = "19:00";

    /// <summary>Localitatea depozitului.</summary>
    public string Depot { get; init; } = Settings.Depot.DefaultCity; // tipul Depot, nu proprietatea cu același nume

    /// <summary>Regula de rotație a stocului pentru produsele fără una pe fișă (cheia, <see cref="Warehouse.Rotation.StockRotation"/>).</summary>
    public string Rotation { get; init; } = Warehouse.Rotation.StockRotation.Default.Key;

    /// <summary>Comandă mare de la atâtea cutii …</summary>
    public double? BigParcels { get; init; } = 8;

    /// <summary>… sau de la atâția m³ (sau dacă are palet).</summary>
    public double? BigM3 { get; init; } = 0.6;

    /// <summary>Cursa unei mașini pe zi (dus-întors) nu trece automat de atât.</summary>
    public double? MaxRouteKm { get; init; } = 800;

    /// <summary>Coletele mici la cel mult atâția km de drumul mașinii merg cu ea.</summary>
    public double? MaxDetourKm { get; init; } = 15;

    /// <summary>Comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât.</summary>
    public double? MaxDetourBigKm { get; init; } = 60;

    /// <summary>Lei pe km, pentru flota proprie.</summary>
    public double? CostPerKm { get; init; } = 2.5;

    /// <summary>Transportatorii firmei (cel puțin unul): pe unde pleacă ce nu duce flota.</summary>
    public IReadOnlyList<CarrierDocument> Carriers { get; init; } =
    [
        new() { Id = "platforma", Name = "Platformă curierat", PerParcel = 18, Color = 1 },
        new() { Id = "curier", Name = "Curier", PerParcel = 16, Color = 2 },
    ];

    /// <summary>Firma (expeditorul de pe foi) și adresa depozitului (locul de plecare).</summary>
    public Company Company { get; init; } = new();

    /// <summary>Zonă → transportatorul comenzilor mici.</summary>
    public IReadOnlyDictionary<string, string> SmallByZone { get; init; } = new Dictionary<string, string>
    {
        ["bucuresti-ilfov"] = "curier",
        ["muntenia"] = "platforma",
        ["oltenia"] = "platforma",
        ["dobrogea"] = "curier",
        ["moldova"] = "platforma",
        ["transilvania"] = "platforma",
        ["banat"] = "curier",
        ["crisana-maramures"] = "curier",
    };
}

/// <summary>Un transportator în <see cref="SettingsDocument"/>.</summary>
public sealed record CarrierDocument
{
    /// <summary>Cheia; unul nou, din pagina Setări, are o cheie de pagină până la salvare (<see cref="SettingsSubmission"/>).</summary>
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public double? PerParcel { get; init; }

    public string Integration { get; init; } = Carrier.Manual;

    /// <summary>1 … <see cref="Carrier.Colors"/>; altceva: următoarea culoare, la salvare.</summary>
    public int Color { get; init; }

    public CarrierOptionsDocument? Options { get; init; }

    /// <summary>Cheia API, doar când vine din pagina Setări: nu se salvează aici și nu se trimite înapoi.</summary>
    public string? ApiKey { get; init; }

    public Carrier ToCarrier() => new(
        Id,
        Name,
        PerParcel ?? 0,
        Integration,
        Color is >= 1 and <= Carrier.Colors ? Color : 1,
        Integration == Carrier.InnoshipIntegration ? new InnoshipOptions(Options?.Location ?? "", Options?.CourierId, Options?.ServiceId ?? 1) : null);

    public static CarrierDocument From(Carrier carrier) => new()
    {
        Id = carrier.Id,
        Name = carrier.Name,
        PerParcel = carrier.PerParcel,
        Integration = carrier.Integration,
        Color = carrier.Color,
        Options = carrier.Innoship is { } innoship
            ? new CarrierOptionsDocument { Location = innoship.Location, CourierId = innoship.CourierId, ServiceId = innoship.ServiceId }
            : null,
    };
}

/// <summary>Opțiunile integrării Innoship în <see cref="SettingsDocument"/> (vezi <see cref="InnoshipOptions"/>).</summary>
public sealed record CarrierOptionsDocument
{
    public string Location { get; init; } = "";

    public int? CourierId { get; init; }

    public int? ServiceId { get; init; }
}
