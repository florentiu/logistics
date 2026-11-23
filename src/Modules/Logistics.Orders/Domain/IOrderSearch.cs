namespace Logistics.Orders.Domain;

/// <summary>
/// Căutarea în comenzi: pagina Comenzi, <c>/api/orders</c> și căutarea aplicației (Ctrl K). Doar
/// citește. Implementarea e în <c>Infrastructure/</c> (<c>OrderSearch</c>, pe PostgreSQL).
/// </summary>
public interface IOrderSearch
{
    /// <summary>Comenzile găsite, în ordinea cerută, cel mult <paramref name="limit"/>, de la <paramref name="offset"/> (o pagină).</summary>
    Task<IReadOnlyList<OrderRecord>> FindAsync(OrderQuery query, OrderSort sort, int? limit = null, long offset = 0, CancellationToken cancellationToken = default);

    /// <summary>Câte comenzi sunt, cu câte colete și ce volum, pe toate paginile.</summary>
    Task<OrderTotals> TotalsAsync(OrderQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ce comenzi se caută. Fiecare condiție dată (nu null, nu goală) le restrânge; fără niciuna, toate.
/// </summary>
public sealed record OrderQuery
{
    /// <summary>Primite în ziua asta (ora României).</summary>
    public DateOnly? Day { get; init; }

    /// <summary>Primite de la momentul ăsta (inclusiv) ...</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>... până la momentul ăsta (exclusiv).</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Textul căutat în număr, client și localitate, fără să conteze literele mari.</summary>
    public string? Text { get; init; }

    /// <summary>Zona (<c>Locations.Zones</c>).</summary>
    public string? Zone { get; init; }

    /// <summary>Doar numerele astea (de exemplu cele cu un anumit transport).</summary>
    public IReadOnlyCollection<string>? Numbers { get; init; }
}

/// <summary>Ordinea comenzilor găsite.</summary>
public enum OrderSort
{
    /// <summary>Cele mai noi întâi (pagina Comenzi).</summary>
    Newest,

    /// <summary>Cele mai vechi întâi (<c>/api/orders</c>).</summary>
    Oldest,

    /// <summary>Numărul scris întreg (<see cref="OrderQuery.Text"/>) primul, apoi cele mai noi (căutarea aplicației).</summary>
    ExactNumberFirst,
}

/// <summary>Comenzile găsite, pe toate paginile: câte sunt, câte colete au și ce volum (m³).</summary>
public sealed record OrderTotals(int Orders, long Parcels, double VolumeM3);
