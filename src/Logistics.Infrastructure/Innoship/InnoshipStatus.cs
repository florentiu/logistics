using System.Collections.Frozen;
using Logistics.Domain.Shipping;

namespace Logistics.Infrastructure.Innoship;

/// <summary>
/// Stările Innoship (documentația lor: „Order status”, 1 … 110) traduse în stările noastre.
/// Singurul loc din aplicație care știe codurile Innoship.
/// </summary>
internal static class InnoshipStatus
{
    private static readonly FrozenDictionary<int, ShipmentStatus> Map = new Dictionary<int, ShipmentStatus>
    {
        [1] = ShipmentStatus.Booked,           // New: eticheta e creată
        [2] = ShipmentStatus.HandedOver,       // Picked-Up
        [3] = ShipmentStatus.HandedOver,       // Handover
        [4] = ShipmentStatus.Issue,            // Missing status after Handover
        [10] = ShipmentStatus.InTransit,       // In Courier WH
        [20] = ShipmentStatus.InTransit,       // In Transit
        [21] = ShipmentStatus.InTransit,       // Customs Cleared
        [22] = ShipmentStatus.InTransit,       // Customs Pending Clearance
        [30] = ShipmentStatus.OutForDelivery,  // Out for Delivery
        [31] = ShipmentStatus.Issue,           // Bad Address
        [33] = ShipmentStatus.Issue,           // Damaged
        [34] = ShipmentStatus.Issue,           // Delayed
        [35] = ShipmentStatus.Issue,           // Not Delivered
        [36] = ShipmentStatus.Issue,           // Not Home
        [37] = ShipmentStatus.Issue,           // Closed on Arrival
        [38] = ShipmentStatus.Issue,           // On hold
        [39] = ShipmentStatus.InTransit,       // Redirected
        [40] = ShipmentStatus.Issue,           // Refused
        [41] = ShipmentStatus.Issue,           // Scan Error / Missing Info
        [42] = ShipmentStatus.InTransit,       // Scheduled
        [43] = ShipmentStatus.InTransit,       // Security Check
        [44] = ShipmentStatus.OutForDelivery,  // Customer pick-up
        [45] = ShipmentStatus.OutForDelivery,  // Loaded into locker
        [46] = ShipmentStatus.Issue,           // Storage duration exceeded
        [47] = ShipmentStatus.Issue,           // Locker issues
        [48] = ShipmentStatus.Issue,           // Pending Returned
        [49] = ShipmentStatus.Issue,           // Customs Info Required
        [100] = ShipmentStatus.Delivered,      // Delivered
        [101] = ShipmentStatus.Issue,          // Destroyed
        [102] = ShipmentStatus.Issue,          // Lost
        [103] = ShipmentStatus.Delivered,      // Partial Delivery
        [104] = ShipmentStatus.Returned,       // Returned
        [105] = ShipmentStatus.Issue,          // Compensated
        [106] = ShipmentStatus.Cancelled,      // Canceled (de expeditor)
        [107] = ShipmentStatus.Cancelled,      // Canceled by Carrier
        [108] = ShipmentStatus.Cancelled,      // Canceled by System
        [110] = ShipmentStatus.Returned,       // Return Confirmed
        // 90 (Custom Status 1) și 109 (Tracking expired) nu spun unde e coletul: se lasă deoparte
    }.ToFrozenDictionary();

    /// <summary>Starea noastră pentru codul Innoship, sau null dacă nu spune nimic despre colet.</summary>
    public static ShipmentStatus? ToStatus(int id) => Map.TryGetValue(id, out var status) ? status : null;
}
