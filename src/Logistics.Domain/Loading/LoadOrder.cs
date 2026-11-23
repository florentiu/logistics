using Logistics.Domain.Orders;
using Logistics.Domain.Warehouse;

namespace Logistics.Domain.Loading;

/// <summary>O comandă a unei încărcături: a câta oprire e (la flotă) și lista ei de culegere, dacă are.</summary>
public sealed record LoadOrder(Order Order, int? Stop, Pick? Pick)
{
    /// <summary>Are ceva de luat din depozit (produse cu cod)? Altfel se încarcă așa cum e.</summary>
    public bool FromWarehouse => Order.Products().Count > 0;

    /// <summary>Se poate încărca: e culeasă (sau încărcată deja) ori nu are nimic de cules.</summary>
    public bool IsReady => !FromWarehouse || Pick?.Status is PickStatus.Picked or PickStatus.Loaded;

    /// <summary>Unde e, pentru oameni: starea listei de culegere sau de ce nu are una.</summary>
    public string State => !FromWarehouse ? "Fără produse din depozit" : Pick?.Status.Title ?? "Fără listă de culegere";

    /// <summary>Culoarea stării: danger (fără listă), warning (de cules), accent (la expediere), success (încărcată) sau neutră.</summary>
    public string Tone => !FromWarehouse ? "" : Pick?.Status switch
    {
        null => "danger",
        PickStatus.Open => "warning",
        PickStatus.Picked => "accent",
        _ => "success",
    };
}
