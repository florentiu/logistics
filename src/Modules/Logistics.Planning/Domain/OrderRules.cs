using Logistics.Orders.Domain;
using Logistics.Settings.Domain;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Planning.Domain;

/// <summary>
/// Pragurile din Setări aplicate unei comenzi. Stau aici, nu în <see cref="PlanningRules"/>:
/// Setările nu știu de comenzi (Comenzile folosesc Setările, nu invers).
/// </summary>
public static class OrderRules
{
    extension(PlanningRules rules)
    {
        /// <summary>Comandă mare: multe colete, volum mare sau palet. Pleacă cu flota proprie.</summary>
        public bool IsBig(Order order) => order.Parcels >= rules.BigParcels || order.M3 >= rules.BigM3 || order.HasPallet;
    }

    extension(PlanningRules)
    {
        /// <summary>Cât costă comanda prin transportatorul dat; null pentru flotă (costul ei e pe km).</summary>
        public static double? ParcelCost(Carrier? carrier, Order order) => carrier is null ? null : carrier.PerParcel * order.Parcels;
    }
}
