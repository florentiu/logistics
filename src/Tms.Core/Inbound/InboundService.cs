using System.Text.Json.Nodes;
using Tms.History;

namespace Tms.Inbound;

/// <summary>
/// Ce se face cu sosirile: poarta, rampa, recepția, plecarea, anularea și lămurirea
/// diferențelor. Fiecare pas intră în istoricul firmei (cine, când, ce); la recepție află și
/// modulele înscrise (<see cref="IReceiptObserver"/>).
/// </summary>
/// <param name="arrivals">Sosirile.</param>
/// <param name="history">Istoricul firmei.</param>
/// <param name="clock">Ceasul.</param>
/// <param name="rules">Rampele și programările.</param>
/// <param name="observers">Cine află când se recepționează o sosire (modulele înscrise).</param>
public sealed class InboundService(
    IArrivalRepository arrivals,
    HistoryLog history,
    TimeProvider clock,
    InboundRules rules,
    IEnumerable<IReceiptObserver>? observers = null)
{
    public InboundRules Rules => rules;

    public async Task<Arrival> CheckInAsync(int id, string plate, CancellationToken cancellationToken = default)
    {
        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).CheckIn(plate, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalCheckedIn, arrival.Number, new JsonObject { ["plate"] = arrival.Plate, ["supplier"] = arrival.Supplier }, cancellationToken).ConfigureAwait(false);

        return arrival;
    }

    public async Task<Arrival> DockAsync(int id, int dock, CancellationToken cancellationToken = default)
    {
        if (!rules.DockNumbers.Contains(dock))
        {
            throw new InvalidArrivalStepException($"Depozitul are rampele 1–{rules.Docks}.");
        }
        var busy = await arrivals.UnloadingAtAsync(dock, cancellationToken).ConfigureAwait(false);
        if (busy is not null && busy.Id != id)
        {
            throw new InvalidArrivalStepException($"La rampa {dock} se descarcă {busy.Number} ({busy.Supplier}). Alege altă rampă.");
        }

        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).DockAt(dock, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalDocked, arrival.Number, new JsonObject { ["dock"] = dock, ["plate"] = arrival.Plate }, cancellationToken).ConfigureAwait(false);

        return arrival;
    }

    /// <param name="id">Sosirea.</param>
    /// <param name="counts">Cod produs → cantitățile numărate.</param>
    /// <param name="cancellationToken">Oprește pasul.</param>
    public async Task<Arrival> ReceiveAsync(int id, IReadOnlyDictionary<string, LineCount> counts, CancellationToken cancellationToken = default)
    {
        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Receive(counts, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalReceived, arrival.Number, new JsonObject
        {
            ["lines"] = arrival.Lines.Count,
            ["issues"] = new JsonArray([.. arrival.Issues.Select(l => (JsonNode?)$"{l.Name}: {l.Issue()}")]),
        }, cancellationToken).ConfigureAwait(false);
        foreach (var observer in observers ?? [])
        {
            await observer.ReceivedAsync(arrival, cancellationToken).ConfigureAwait(false);
        }

        return arrival;
    }

    public async Task<Arrival> DepartAsync(int id, CancellationToken cancellationToken = default)
    {
        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Depart(clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalDeparted, arrival.Number, new JsonObject { ["plate"] = arrival.Plate }, cancellationToken).ConfigureAwait(false);

        return arrival;
    }

    public async Task<Arrival> CancelAsync(int id, CancellationToken cancellationToken = default)
    {
        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Cancel(), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalCancelled, arrival.Number, new JsonObject { ["supplier"] = arrival.Supplier }, cancellationToken).ConfigureAwait(false);

        return arrival;
    }

    public async Task<Arrival> ResolveAsync(int id, string note, CancellationToken cancellationToken = default)
    {
        var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Resolve(note, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
        await history.RecordAsync(HistoryAction.ArrivalResolved, arrival.Number, new JsonObject { ["note"] = arrival.Resolution }, cancellationToken).ConfigureAwait(false);

        return arrival;
    }

    private Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken) => arrivals.SaveAsync(arrival, cancellationToken);

    private async Task<Arrival> GetAsync(int id, CancellationToken cancellationToken) =>
        await arrivals.FindAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new ArrivalNotFoundException($"Nu există sosirea {id}.");
}
