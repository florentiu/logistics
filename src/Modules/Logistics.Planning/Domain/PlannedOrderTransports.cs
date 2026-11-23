using Logistics.Orders.Domain;
using Logistics.Settings.Domain.Transport;

namespace Logistics.Planning.Domain;

/// <summary>
/// Transportul comenzilor pentru pagina Comenzi (<see cref="IOrderTransports"/>): din planul de
/// azi, calculat o singură dată pentru toată pagina, și din planurile confirmate
/// (<see cref="TransportLookup"/>).
/// </summary>
public sealed class PlannedOrderTransports(PlanService planning, TransportLookup transports) : IOrderTransports
{
    public async Task<IOrderTransportsToday> TodayAsync(CancellationToken cancellationToken = default) =>
        new Today(await planning.PlanAsync(cancellationToken).ConfigureAwait(false), transports);

    private sealed class Today(DayPlan day, TransportLookup transports) : IOrderTransportsToday
    {
        public IReadOnlyDictionary<string, string> Filters => OrderTransport.Filters(day.Settings.Rules.Carriers);

        public Task<IReadOnlyList<string>> NumbersWithAsync(string filter, CancellationToken cancellationToken = default) =>
            transports.NumbersWithAsync(day, filter, cancellationToken);

        public Task<IReadOnlyDictionary<string, OrderTransport>> FindAsync(IReadOnlyList<string> numbers, CancellationToken cancellationToken = default) =>
            transports.FindAsync(day, numbers, cancellationToken);
    }
}
