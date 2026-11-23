namespace Logistics.Domain.Shipping;

/// <summary>
/// Starea unei expedieri și trecerile permise (o mașină de stări). Transportatorii își traduc
/// stările în acestea (Innoship are peste 40), deci paginile nu depind de niciun furnizor.
/// </summary>
/// <remarks>
/// De expediat → AWB generat → Predată → În tranzit → În livrare → Livrată; din AWB generat
/// se poate înapoi la De expediat (AWB anulat), iar de pe drum în Problemă sau Returnată.
/// Anulată, Livrată și Returnată sunt finale.
/// </remarks>
public enum ShipmentStatus
{
    Ready,
    Booked,
    HandedOver,
    InTransit,
    OutForDelivery,
    Issue,
    Delivered,
    Returned,
    Cancelled,
}

public static class ShipmentStatusExtensions
{
    extension(ShipmentStatus status)
    {
        /// <summary>Cheia salvată („handed_over”).</summary>
        public string Value => status switch
        {
            ShipmentStatus.Ready => "ready",
            ShipmentStatus.Booked => "booked",
            ShipmentStatus.HandedOver => "handed_over",
            ShipmentStatus.InTransit => "in_transit",
            ShipmentStatus.OutForDelivery => "out_for_delivery",
            ShipmentStatus.Issue => "issue",
            ShipmentStatus.Delivered => "delivered",
            ShipmentStatus.Returned => "returned",
            ShipmentStatus.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        /// <summary>O singură expediere („Predată curierului”).</summary>
        public string Title => status switch
        {
            ShipmentStatus.Ready => "De expediat",
            ShipmentStatus.Booked => "AWB generat",
            ShipmentStatus.HandedOver => "Predată curierului",
            ShipmentStatus.InTransit => "În tranzit",
            ShipmentStatus.OutForDelivery => "În livrare",
            ShipmentStatus.Issue => "Problemă",
            ShipmentStatus.Delivered => "Livrată",
            ShipmentStatus.Returned => "Returnată",
            ShipmentStatus.Cancelled => "Anulată",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        /// <summary>În meniul de stări (mai multe expedieri: „Predate”).</summary>
        public string MenuTitle => status switch
        {
            ShipmentStatus.HandedOver => "Predate",
            ShipmentStatus.Issue => "Probleme",
            ShipmentStatus.Delivered => "Livrate",
            ShipmentStatus.Returned => "Returnate",
            ShipmentStatus.Cancelled => "Anulate",
            _ => status.Title,
        };

        /// <summary>Culoarea stării: accent (pe drum), success, warning, danger sau neutră ("").</summary>
        public string Tone => status switch
        {
            ShipmentStatus.Booked or ShipmentStatus.HandedOver or ShipmentStatus.InTransit or ShipmentStatus.OutForDelivery => "accent",
            ShipmentStatus.Issue => "danger",
            ShipmentStatus.Delivered => "success",
            ShipmentStatus.Returned => "warning",
            _ => "",
        };

        /// <summary>
        /// Stările în care poate trece. Transportatorii pot sări pași (din AWB generat direct în
        /// tranzit), deci sunt permise și salturile înainte.
        /// </summary>
        public IReadOnlyList<ShipmentStatus> Next => status switch
        {
            ShipmentStatus.Ready => [ShipmentStatus.Booked, ShipmentStatus.Cancelled],
            ShipmentStatus.Booked =>
            [
                ShipmentStatus.Ready, ShipmentStatus.HandedOver, ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery,
                ShipmentStatus.Issue, ShipmentStatus.Delivered, ShipmentStatus.Returned, ShipmentStatus.Cancelled,
            ],
            ShipmentStatus.HandedOver => [ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery, ShipmentStatus.Issue, ShipmentStatus.Delivered, ShipmentStatus.Returned],
            ShipmentStatus.InTransit => [ShipmentStatus.OutForDelivery, ShipmentStatus.Issue, ShipmentStatus.Delivered, ShipmentStatus.Returned],
            ShipmentStatus.OutForDelivery => [ShipmentStatus.InTransit, ShipmentStatus.Issue, ShipmentStatus.Delivered, ShipmentStatus.Returned],
            ShipmentStatus.Issue => [ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery, ShipmentStatus.Delivered, ShipmentStatus.Returned, ShipmentStatus.Cancelled],
            _ => [],
        };

        public bool CanMoveTo(ShipmentStatus to) => status.Next.Contains(to);

        public bool IsFinal => status.Next.Count == 0;
    }

    extension(ShipmentStatus)
    {
        public static ShipmentStatus? TryFrom(string value)
        {
            foreach (var status in Enum.GetValues<ShipmentStatus>())
            {
                if (status.Value == value)
                {
                    return status;
                }
            }

            return null;
        }
    }
}
