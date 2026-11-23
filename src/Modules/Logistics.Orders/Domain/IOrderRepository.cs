namespace Logistics.Orders.Domain;

/// <summary>Comenzile primite (din ERP), cu coletele și liniile lor.</summary>
public interface IOrderRepository
{
    /// <summary>Comenzile primite în [from, to), în ordinea primirii (to null = până acum).</summary>
    Task<IReadOnlyList<Order>> BetweenAsync(DateTime from, DateTime? to, CancellationToken cancellationToken = default);

    /// <summary>Comanda cu numărul dat, sau null.</summary>
    Task<Order?> FindAsync(string number, CancellationToken cancellationToken = default);

    /// <summary>Comenzile cu numerele date, după număr; cele care nu există lipsesc.</summary>
    Task<IReadOnlyDictionary<string, Order>> FindManyAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken = default);
}
