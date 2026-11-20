namespace Tms.Orders;

/// <summary>
/// Comenzile primite. Implementările citesc rânduri în forma tabelei de comenzi și le dau
/// prin <see cref="Order.FromRow"/>: number, received_at, client, client_cui, street,
/// street_no, postal_code, city, county, zone, lat, lng, packages (JSON: l, w, h în cm, kg),
/// lines (JSON, pentru culegere și pragul UIT de pe foi), phone, email.
/// </summary>
public interface IOrderRepository
{
    /// <summary>Comenzile primite în [from, to), în ordinea primirii (to null = până acum).</summary>
    Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default);

    /// <summary>Comanda cu numărul dat, sau null.</summary>
    Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default);

    /// <summary>Comenzile cu numerele date, după număr; cele care nu există lipsesc.</summary>
    Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default);
}
