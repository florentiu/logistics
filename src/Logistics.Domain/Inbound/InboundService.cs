using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Inbound;

/// <summary>
/// Ce se face cu sosirile: poarta, rampa, recepția, plecarea, anularea și lămurirea
/// diferențelor. Fiecare pas intră în istoricul firmei (cine, când, ce); la recepție află și
/// observatorii înscriși (<see cref="IReceiptObserver"/>).
/// </summary>
/// <remarks>
/// Fiecare pas e o unitate de lucru (<see cref="IUnitOfWork"/>): sosirea, istoricul și ce fac
/// observatorii la recepție (marfa intrată în stoc) se salvează împreună sau deloc.
/// </remarks>
/// <param name="arrivals">Sosirile.</param>
/// <param name="docks">Rampele depozitului.</param>
/// <param name="unitOfWork">Unitatea de lucru a fiecărui pas.</param>
/// <param name="history">Istoricul firmei.</param>
/// <param name="clock">Ceasul.</param>
/// <param name="rules">Programările, toleranța și așteptarea la poartă.</param>
/// <param name="observers">Cine află când se recepționează o sosire (observatorii înscriși).</param>
public sealed class InboundService(
    IArrivalRepository arrivals,
    IDocks docks,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    InboundRules rules,
    IEnumerable<IReceiptObserver>? observers = null)
{
    public InboundRules Rules => rules;

    public Task<Arrival> CheckInAsync(int id, string plate, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).CheckIn(plate, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ArrivalCheckedIn, arrival.Number, new JsonObject { ["plate"] = arrival.Plate, ["supplier"] = arrival.Supplier }, cancellationToken).ConfigureAwait(false);

                return arrival;
            },
            cancellationToken);

    public Task<Arrival> DockAsync(int id, int dock, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                if (!(await docks.NumbersAsync(cancellationToken).ConfigureAwait(false)).Contains(dock))
                {
                    throw new InvalidArrivalStepException($"Depozitul nu are rampa {dock}.");
                }
                var busy = await arrivals.UnloadingAtAsync(dock, cancellationToken).ConfigureAwait(false);
                if (busy is not null && busy.Id != id)
                {
                    throw new InvalidArrivalStepException($"La rampa {dock} se descarcă {busy.Number} ({busy.Supplier}). Alege altă rampă.");
                }

                var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).DockAt(dock, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ArrivalDocked, arrival.Number, new JsonObject { ["dock"] = dock, ["plate"] = arrival.Plate }, cancellationToken).ConfigureAwait(false);

                return arrival;
            },
            cancellationToken);

    /// <summary>
    /// Recepția: cantitățile numărate, istoricul și ce fac observatorii (Depozitul pune marfa bună
    /// în stoc). Dacă un observator eșuează, sosirea nu e recepționată.
    /// </summary>
    /// <param name="id">Sosirea.</param>
    /// <param name="counts">Cod produs → cantitățile numărate.</param>
    /// <param name="cancellationToken">Oprește pasul.</param>
    public Task<Arrival> ReceiveAsync(int id, IReadOnlyDictionary<string, LineCount> counts, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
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
            },
            cancellationToken);

    public Task<Arrival> DepartAsync(int id, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Depart(clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ArrivalDeparted, arrival.Number, new JsonObject { ["plate"] = arrival.Plate }, cancellationToken).ConfigureAwait(false);

                return arrival;
            },
            cancellationToken);

    public Task<Arrival> CancelAsync(int id, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Cancel(), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ArrivalCancelled, arrival.Number, new JsonObject { ["supplier"] = arrival.Supplier }, cancellationToken).ConfigureAwait(false);

                return arrival;
            },
            cancellationToken);

    public Task<Arrival> ResolveAsync(int id, string note, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var arrival = await SaveAsync((await GetAsync(id, cancellationToken).ConfigureAwait(false)).Resolve(note, clock.GetLocalNow()), cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ArrivalResolved, arrival.Number, new JsonObject { ["note"] = arrival.Resolution }, cancellationToken).ConfigureAwait(false);

                return arrival;
            },
            cancellationToken);

    private Task<Arrival> SaveAsync(Arrival arrival, CancellationToken cancellationToken) => arrivals.SaveAsync(arrival, cancellationToken);

    private async Task<Arrival> GetAsync(int id, CancellationToken cancellationToken) =>
        await arrivals.FindAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new ArrivalNotFoundException($"Nu există sosirea {id}.");
}
