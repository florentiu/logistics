using Logistics.Settings.Domain.Transport;

namespace Logistics.Orders.Domain;

/// <summary>
/// Cu ce pleacă comenzile, pentru pagina Comenzi. Comenzile nu știu de plan: îl știe
/// Planificarea, care folosește Comenzile, nu invers. Ea dă implementarea
/// (<c>PlannedOrderTransports</c>).
/// </summary>
public interface IOrderTransports
{
    /// <summary>Ce se știe azi despre transportul comenzilor (planul de azi se calculează o singură dată).</summary>
    Task<IOrderTransportsToday> TodayAsync(CancellationToken cancellationToken = default);
}

/// <summary>Transportul comenzilor, după planul de azi și după planurile confirmate.</summary>
public interface IOrderTransportsToday
{
    /// <summary>Transporturile din filtrul paginii: cheie → nume (<see cref="OrderTransport.Filters"/>).</summary>
    IReadOnlyDictionary<string, string> Filters { get; }

    /// <summary>Numerele comenzilor cu transportul ales în filtru (o cheie din <see cref="Filters"/>).</summary>
    Task<IReadOnlyList<string>> NumbersWithAsync(string filter, CancellationToken cancellationToken = default);

    /// <summary>Câte un transport pentru fiecare număr cerut, în ordinea cerută.</summary>
    Task<IReadOnlyDictionary<string, OrderTransport>> FindAsync(IReadOnlyList<string> numbers, CancellationToken cancellationToken = default);
}
