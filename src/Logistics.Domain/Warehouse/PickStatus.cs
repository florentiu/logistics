namespace Logistics.Domain.Warehouse;

/// <summary>Drumul listei de culegere a unei comenzi: de cules, culeasă (în zona de expediere), încărcată.</summary>
public enum PickStatus
{
    Open,
    Picked,
    Loaded,
}

public static class PickStatusExtensions
{
    extension(PickStatus status)
    {
        /// <summary>Cheia salvată („picked”).</summary>
        public string Value => status switch
        {
            PickStatus.Open => "open",
            PickStatus.Picked => "picked",
            PickStatus.Loaded => "loaded",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        public string Title => status switch
        {
            PickStatus.Open => "De cules",
            PickStatus.Picked => "La expediere",
            PickStatus.Loaded => "Încărcată",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    extension(PickStatus)
    {
        public static PickStatus? TryFrom(string value) => value switch
        {
            "open" => PickStatus.Open,
            "picked" => PickStatus.Picked,
            "loaded" => PickStatus.Loaded,
            _ => null,
        };
    }
}
