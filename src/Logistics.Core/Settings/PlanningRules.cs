using Logistics.Orders;
using Logistics.Transport;

namespace Logistics.Settings;

/// <summary>
/// Pragurile din Setări după care se planifică (valorile implicite: <see cref="SettingsDocument"/>)
/// și transportatorii firmei.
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
    /// <summary>Comandă mare: multe colete, volum mare sau palet. Pleacă cu flota proprie.</summary>
    public bool IsBig(Order order) => order.Parcels >= BigParcels || order.M3 >= BigM3 || order.HasPallet;

    /// <summary>Prin cine pleacă o comandă mică din zona dată (primul transportator, dacă zona nu are unul).</summary>
    public Carrier SmallCarrierFor(string zone) => Carriers.Find(SmallByZone.GetValueOrDefault(zone, "")) ?? Carriers.First;

    /// <summary>Cât costă comanda prin transportatorul dat; null pentru flotă (costul ei e pe km).</summary>
    public static double? ParcelCost(Carrier? carrier, Order order) => carrier is null ? null : carrier.PerParcel * order.Parcels;

    /// <summary>Cât ar costa comanda prin transportatorul zonei ei.</summary>
    public double CourierCost(Order order) => SmallCarrierFor(order.Zone).PerParcel * order.Parcels;
}
