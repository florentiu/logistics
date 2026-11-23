namespace Logistics.Domain.Shipping;

/// <summary>
/// Ce se numără la expedieri pentru „De rezolvat”. Doar citește. Implementarea e în
/// infrastructură (<c>ShipmentAlerts</c>, pe PostgreSQL).
/// </summary>
public interface IShipmentAlerts
{
    /// <summary>
    /// Câte cereri către transportator au rămas fără răspuns clar: s-au terminat fără răspuns sau
    /// s-au făcut înainte de <paramref name="askedBefore"/> (ca <see cref="CarrierRequest.IsUnanswered"/>).
    /// </summary>
    Task<int> UnansweredAsync(DateTimeOffset askedBefore, CancellationToken cancellationToken = default);

    /// <summary>Câte expedieri sunt într-una din stări, cu ultima schimbare înainte de <paramref name="updatedBefore"/> sau de la <paramref name="updatedSince"/> încoace.</summary>
    Task<int> CountAsync(
        IReadOnlyCollection<ShipmentStatus> statuses,
        DateTimeOffset? updatedBefore = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default);

    /// <summary>Ultima problemă raportată la o expediere care e încă cu problemă: nota și comanda.</summary>
    Task<(string Note, string OrderNumber)?> LastIssueAsync(CancellationToken cancellationToken = default);

    /// <summary>Expedierile încă fără AWB din planurile de dinainte de <paramref name="day"/>: câte sunt și ziua celei mai vechi.</summary>
    Task<(int Count, DateOnly? Oldest)> ReadyBeforeAsync(DateOnly day, CancellationToken cancellationToken = default);
}
