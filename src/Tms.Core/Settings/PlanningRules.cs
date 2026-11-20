using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using Tms.Orders;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Settings;

/// <summary>
/// Pragurile din Setări după care se planifică (vezi <see cref="CompanySettings.DefaultValues"/>) și
/// transportatorii firmei.
/// </summary>
/// <param name="BigParcels">Comandă mare de la atâtea cutii.</param>
/// <param name="BigM3">... sau de la atâția m³ (sau dacă are palet).</param>
/// <param name="MaxRouteKm">Cursa unei mașini pe zi (dus-întors) nu trece automat de atât.</param>
/// <param name="MaxDetourKm">Coletele mici la cel mult atâția km de drumul mașinii merg cu ea.</param>
/// <param name="MaxDetourBigKm">Comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât.</param>
/// <param name="CostPerKm">Lei pe km pentru flota proprie.</param>
/// <param name="Carriers">Transportatorii firmei.</param>
/// <param name="SmallByZone">Zonă → transportatorul comenzilor mici.</param>
public sealed record PlanningRules(
    double BigParcels,
    double BigM3,
    double MaxRouteKm,
    double MaxDetourKm,
    double MaxDetourBigKm,
    double CostPerKm,
    Carriers Carriers,
    IReadOnlyDictionary<string, string> SmallByZone)
{
    /// <summary>Din setările complete (deja peste valorile implicite, vezi <see cref="CompanySettings.FromArray"/>).</summary>
    public static PlanningRules FromSettings(JsonObject settings)
    {
        var defaults = CompanySettings.DefaultValues();
        double Number(string key) => settings[key].ReadDouble(fallback: defaults[key].ReadDouble());

        return new PlanningRules(
            BigParcels: Number("bigParcels"),
            BigM3: Number("bigM3"),
            MaxRouteKm: Number("maxRouteKm"),
            MaxDetourKm: Number("maxDetourKm"),
            MaxDetourBigKm: Number("maxDetourBigKm"),
            CostPerKm: Number("costPerKm"),
            Carriers: Carriers.FromArray(settings["carriers"] as JsonArray ?? []),
            SmallByZone: new ReadOnlyDictionary<string, string>(new OrderedDictionary<string, string>(
                (settings["smallByZone"] as JsonObject ?? []).Select(z => KeyValuePair.Create(z.Key, z.Value.ReadString())))));
    }

    /// <summary>Comandă mare: multe colete, volum mare sau palet. Pleacă cu flota proprie.</summary>
    public bool IsBig(Order order) => order.Parcels >= BigParcels || order.M3 >= BigM3 || order.HasPallet;

    /// <summary>Prin cine pleacă o comandă mică din zona dată (primul transportator, dacă zona nu are unul).</summary>
    public Carrier SmallCarrierFor(string zone) => Carriers.Find(SmallByZone.GetValueOrDefault(zone, "")) ?? Carriers.First;

    /// <summary>Cât costă comanda prin transportatorul dat; null pentru flotă (costul ei e pe km).</summary>
    public static double? ParcelCost(Carrier? carrier, Order order) => carrier is null ? null : carrier.PerParcel * order.Parcels;

    /// <summary>Cât ar costa comanda prin transportatorul zonei ei.</summary>
    public double CourierCost(Order order) => SmallCarrierFor(order.Zone).PerParcel * order.Parcels;
}
