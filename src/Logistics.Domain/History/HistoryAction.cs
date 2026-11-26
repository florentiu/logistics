using System.Collections.Frozen;

namespace Logistics.Domain.History;

/// <summary>
/// Ce s-a făcut: acțiunile din plan, de pe foi, din expedieri, din sosiri, din depozit
/// (culegere, încărcare, configurația) și din urmărirea containerelor, care rămân în istoric.
/// </summary>
public enum HistoryAction
{
    PlanMove,
    PlanMovesCleared,
    PlanConfirmed,
    LabelCorrected,
    LabelReset,
    ShipmentsCreated,
    ShipmentBooked,
    ShipmentStatus,
    ShipmentAnswered,
    ArrivalCheckedIn,
    ArrivalDocked,
    ArrivalReceived,
    ArrivalDeparted,
    ArrivalCancelled,
    ArrivalResolved,
    StockPutaway,
    LocationBlocked,
    LocationUnblocked,
    PickDone,
    PickRefilled,
    PickRouted,
    PickLoaded,
    LoadDone,
    LayoutPublished,
    StockRelocated,
    CountStarted,
    CountClosed,
    CountCancelled,
    ProductUpdated,
    ProductsImported,
    ContainerAdded,
    ContainerStopped,
    ContainerSourcesChanged,
}

public static class HistoryActionExtensions
{
    /// <summary>Cheia salvată în istoric și titlul, pentru fiecare acțiune.</summary>
    private static readonly FrozenDictionary<HistoryAction, (string Value, string Title)> Table =
        new Dictionary<HistoryAction, (string Value, string Title)>
        {
            [HistoryAction.PlanMove] = ("plan.move", "Mutare"),
            [HistoryAction.PlanMovesCleared] = ("plan.moves_cleared", "Mutări anulate"),
            [HistoryAction.PlanConfirmed] = ("plan.confirmed", "Plan confirmat"),
            [HistoryAction.LabelCorrected] = ("label.corrected", "Foaie corectată"),
            [HistoryAction.LabelReset] = ("label.reset", "Corecturi șterse"),
            [HistoryAction.ShipmentsCreated] = ("shipment.created", "Expedieri create"),
            [HistoryAction.ShipmentBooked] = ("shipment.booked", "AWB introdus"),
            [HistoryAction.ShipmentStatus] = ("shipment.status", "Stare expediere"),
            [HistoryAction.ShipmentAnswered] = ("shipment.answered", "Rezultat lămurit"),
            [HistoryAction.ArrivalCheckedIn] = ("arrival.checked_in", "Camion la poartă"),
            [HistoryAction.ArrivalDocked] = ("arrival.docked", "Camion la rampă"),
            [HistoryAction.ArrivalReceived] = ("arrival.received", "Recepție"),
            [HistoryAction.ArrivalDeparted] = ("arrival.departed", "Camion plecat"),
            [HistoryAction.ArrivalCancelled] = ("arrival.cancelled", "Aviz anulat"),
            [HistoryAction.ArrivalResolved] = ("arrival.resolved", "Diferențe lămurite"),
            [HistoryAction.StockPutaway] = ("stock.putaway", "Depozitare"),
            [HistoryAction.LocationBlocked] = ("location.blocked", "Locație blocată"),
            [HistoryAction.LocationUnblocked] = ("location.unblocked", "Locație deblocată"),
            [HistoryAction.PickDone] = ("pick.done", "Comandă culeasă"),
            [HistoryAction.PickRefilled] = ("pick.refilled", "Lipsuri completate"),
            [HistoryAction.PickRouted] = ("pick.routed", "Ordinea traseului"),
            [HistoryAction.PickLoaded] = ("pick.loaded", "Comandă încărcată"),
            [HistoryAction.LoadDone] = ("load.done", "Încărcare"),
            [HistoryAction.LayoutPublished] = ("layout.published", "Configurație depozit publicată"),
            [HistoryAction.StockRelocated] = ("stock.relocated", "Mutare între rafturi"),
            [HistoryAction.CountStarted] = ("count.started", "Inventar început"),
            [HistoryAction.CountClosed] = ("count.closed", "Inventar închis"),
            [HistoryAction.CountCancelled] = ("count.cancelled", "Inventar anulat"),
            [HistoryAction.ProductUpdated] = ("product.updated", "Fișa produsului"),
            [HistoryAction.ProductsImported] = ("product.imported", "Fișe de produs importate"),
            [HistoryAction.ContainerAdded] = ("container.added", "Container urmărit"),
            [HistoryAction.ContainerStopped] = ("container.stopped", "Urmărire oprită"),
            [HistoryAction.ContainerSourcesChanged] = ("container.sources", "Surse containere"),
        }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, HistoryAction> ByValue =
        Table.ToFrozenDictionary(action => action.Value.Value, action => action.Key);

    extension(HistoryAction action)
    {
        /// <summary>Cheia salvată în istoric („plan.move”).</summary>
        public string Value => Table[action].Value;

        public string Title => Table[action].Title;
    }

    extension(HistoryAction)
    {
        /// <summary>Acțiunea cu cheia dată, sau null pentru una scoasă din aplicație.</summary>
        public static HistoryAction? TryFrom(string value) => ByValue.TryGetValue(value, out var action) ? action : null;
    }
}
