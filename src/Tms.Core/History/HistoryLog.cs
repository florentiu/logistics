using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.History;

/// <summary>
/// Istoricul acțiunilor: înregistrează cine și când (din <see cref="ICurrentUser"/> și ceas)
/// și îl citește pe zile.
/// </summary>
/// <remarks>În PHP se numea History, ca namespace-ul; în C# numele ar fi fost al namespace-ului.</remarks>
public sealed class HistoryLog(IHistoryRepository entries, TimeProvider clock, ICurrentUser user)
{
    /// <param name="action">Ce s-a făcut.</param>
    /// <param name="subject">Comanda, coletul sau ziua (yyyy-MM-dd).</param>
    /// <param name="details">Ce trebuie să rămână scris (valori și texte de atunci).</param>
    /// <param name="cancellationToken">Oprește scrierea.</param>
    public Task RecordAsync(HistoryAction action, string subject, JsonObject? details = null, CancellationToken cancellationToken = default) =>
        entries.AddAsync(
            new Entry(clock.GetLocalNow(), user.Actor, action, subject, JsonSerializer.SerializeToElement(details ?? [])),
            cancellationToken);

    /// <summary>Acțiunile dintr-o zi, cele mai noi întâi.</summary>
    public Task<IReadOnlyList<Entry>> OfDayAsync(DateOnly day, string? search = null, CancellationToken cancellationToken = default) =>
        entries.BetweenAsync(
            RomanianClock.At(day.ToDateTime(TimeOnly.MinValue)),
            RomanianClock.At(day.AddDays(1).ToDateTime(TimeOnly.MinValue)),
            search,
            cancellationToken);
}
