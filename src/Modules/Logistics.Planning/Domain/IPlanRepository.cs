namespace Logistics.Planning.Domain;

/// <summary>
/// Mutările dispecerului și planurile confirmate. Implementările transformă rândurile în
/// obiecte; ce nu se mai poate citi (de exemplu o destinație veche) se lasă deoparte.
/// </summary>
public interface IPlanRepository
{
    /// <summary>Nr. comandă → unde a mutat-o dispecerul.</summary>
    Task<IReadOnlyDictionary<string, MoveTarget>> MovesAsync(CancellationToken cancellationToken = default);

    Task SaveMoveAsync(string orderNumber, MoveTarget target, DateTimeOffset at, CancellationToken cancellationToken = default);

    Task DeleteMoveAsync(string orderNumber, CancellationToken cancellationToken = default);

    Task ClearMovesAsync(CancellationToken cancellationToken = default);

    /// <summary>Când s-a confirmat planul zilei date, sau null.</summary>
    Task<DateTimeOffset?> ConfirmedAtAsync(DateOnly planDate, CancellationToken cancellationToken = default);

    /// <summary>Înlocuiește ce s-a confirmat pentru ziua dată, într-o singură tranzacție.</summary>
    Task SaveSnapshotAsync(DateOnly planDate, DateTimeOffset at, IReadOnlyList<PlannedOrder> orders, CancellationToken cancellationToken = default);

    /// <summary>Ziua dată nu mai e confirmată.</summary>
    Task DeleteSnapshotAsync(DateOnly planDate, CancellationToken cancellationToken = default);

    /// <summary>Ultima zi cu plan confirmat, cel târziu ziua dată, sau null.</summary>
    Task<DateOnly?> LastConfirmedDayAsync(DateOnly until, CancellationToken cancellationToken = default);

    /// <summary>Ce s-a confirmat în ziua dată, rând cu rând (gol dacă ziua nu e confirmată).</summary>
    Task<IReadOnlyList<PlanItem>> ConfirmedItemsAsync(DateOnly planDate, CancellationToken cancellationToken = default);

    /// <summary>Pe unde au fost confirmate comenzile date (din orice zi): coloana și motivul.</summary>
    Task<IReadOnlyDictionary<string, ConfirmedLane>> ConfirmedLanesAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken = default);

    /// <summary>Numerele comenzilor confirmate în coloana dată.</summary>
    Task<IReadOnlyList<string>> ConfirmedNumbersInAsync(string lane, CancellationToken cancellationToken = default);
}
