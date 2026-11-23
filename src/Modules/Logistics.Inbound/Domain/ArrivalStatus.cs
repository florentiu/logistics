namespace Logistics.Inbound.Domain;

/// <summary>
/// Drumul unei sosiri: anunțată de furnizor (aviz), camionul la poartă, la rampă pentru
/// descărcare, recepționată (cu sau fără diferențe), plecată. Un aviz se poate anula cât
/// camionul n-a ajuns.
/// </summary>
public enum ArrivalStatus
{
    Scheduled,
    AtGate,
    Unloading,
    Received,
    Departed,
    Cancelled,
}

public static class ArrivalStatusExtensions
{
    extension(ArrivalStatus status)
    {
        /// <summary>Cheia salvată („at_gate”).</summary>
        public string Value => status switch
        {
            ArrivalStatus.Scheduled => "scheduled",
            ArrivalStatus.AtGate => "at_gate",
            ArrivalStatus.Unloading => "unloading",
            ArrivalStatus.Received => "received",
            ArrivalStatus.Departed => "departed",
            ArrivalStatus.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        public string Title => status switch
        {
            ArrivalStatus.Scheduled => "Programată",
            ArrivalStatus.AtGate => "La poartă",
            ArrivalStatus.Unloading => "În descărcare",
            ArrivalStatus.Received => "Recepționată",
            ArrivalStatus.Departed => "Plecată",
            ArrivalStatus.Cancelled => "Anulată",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        /// <summary>Culoarea stării: accent (la rampă), warning (așteaptă), success, sau neutră ("").</summary>
        public string Tone => status switch
        {
            ArrivalStatus.AtGate => "warning",
            ArrivalStatus.Unloading => "accent",
            ArrivalStatus.Received => "success",
            _ => "",
        };

        /// <summary>Camionul e în curte (la poartă sau la rampă)?</summary>
        public bool OnSite => status is ArrivalStatus.AtGate or ArrivalStatus.Unloading;
    }

    extension(ArrivalStatus)
    {
        public static ArrivalStatus? TryFrom(string value) => value switch
        {
            "scheduled" => ArrivalStatus.Scheduled,
            "at_gate" => ArrivalStatus.AtGate,
            "unloading" => ArrivalStatus.Unloading,
            "received" => ArrivalStatus.Received,
            "departed" => ArrivalStatus.Departed,
            "cancelled" => ArrivalStatus.Cancelled,
            _ => null,
        };
    }
}
