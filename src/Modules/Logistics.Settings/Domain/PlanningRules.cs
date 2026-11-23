using Logistics.Settings.Domain.Transport;

namespace Logistics.Settings.Domain;

/// <summary>
/// Pragurile din Setări după care se planifică (valorile implicite: <see cref="SettingsDocument"/>)
/// și transportatorii firmei. Ce înseamnă ele pentru o comandă (mare, cât costă) spune
/// planificarea: <c>OrderRules</c>, în modulul Planificare.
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
    /// <summary>Prin cine pleacă o comandă mică din zona dată (primul transportator, dacă zona nu are unul).</summary>
    public Carrier SmallCarrierFor(string zone) => Carriers.Find(SmallByZone.GetValueOrDefault(zone, "")) ?? Carriers.First;
}
