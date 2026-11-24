namespace Logistics.Domain.Warehouse.Counts;

/// <summary>Starea unui inventar.</summary>
public enum CountStatus
{
    /// <summary>Se numără: rafturile lui sunt blocate.</summary>
    Open,

    /// <summary>Închis: diferențele au intrat în stoc, rafturile sunt deblocate.</summary>
    Closed,

    /// <summary>Anulat: stocul a rămas cum era, rafturile sunt deblocate.</summary>
    Cancelled,
}

public static class CountStatusExtensions
{
    extension(CountStatus status)
    {
        /// <summary>Cheia salvată („open”).</summary>
        public string Value => status switch
        {
            CountStatus.Open => "open",
            CountStatus.Closed => "closed",
            CountStatus.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        public string Title => status switch
        {
            CountStatus.Open => "Se numără",
            CountStatus.Closed => "Închis",
            CountStatus.Cancelled => "Anulat",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    extension(CountStatus)
    {
        public static CountStatus? TryFrom(string value) => value switch
        {
            "open" => CountStatus.Open,
            "closed" => CountStatus.Closed,
            "cancelled" => CountStatus.Cancelled,
            _ => null,
        };
    }
}

/// <summary>Un produs dintr-un raft numărat: cât era la pornirea inventarului și cât s-a găsit (null: nenumărat încă).</summary>
public sealed record CountLine(string ProductCode, string ProductName, string Unit, decimal Expected, decimal? Counted = null)
{
    /// <summary>Cât e în plus (pozitiv) sau lipsă (negativ); null cât nu e numărat.</summary>
    public decimal? Difference => Counted - Expected;
}

/// <summary>
/// Un raft din inventar: produsele lui (<see cref="Lines"/>), cine și când l-a numărat și motivul
/// blocării de dinainte (<see cref="PreviousBlock"/>), pus la loc la închidere.
/// </summary>
public sealed record CountLocation(string Code, string? PreviousBlock, IReadOnlyList<CountLine> Lines, DateTimeOffset? CountedAt = null, string? CountedBy = null)
{
    public bool IsCounted => CountedAt is not null;
}

/// <summary>
/// Un inventar: rafturile numărate, cu ce era pe fiecare la pornire și ce s-a găsit. Cât se
/// numără, rafturile sunt blocate cu motivul <see cref="BlockReason"/> („Inventar INV-0003”): nu
/// intră și nu iese marfă. La închidere, diferențele intră în stoc (ajustări), iar rafturile se
/// deblochează. Cu <see cref="Blind"/>, cine numără nu vede cât ar trebui să fie.
/// </summary>
public sealed record StockCount(
    int? Id,
    CountStatus Status,
    bool Blind,
    DateTimeOffset StartedAt,
    string StartedBy,
    IReadOnlyList<CountLocation> Locations,
    DateTimeOffset? ClosedAt = null,
    string? ClosedBy = null)
{
    /// <summary>Începutul motivului de blocare al unui raft la inventar.</summary>
    public const string BlockPrefix = "Inventar INV-";

    /// <summary>„INV-0003”.</summary>
    public string Number => Id is { } id ? $"INV-{id:0000}" : "";

    /// <summary>Motivul blocării rafturilor cât se numără.</summary>
    public string BlockReason => $"Inventar {Number}";

    /// <summary>Raftul e blocat de un inventar (nu de un om)?</summary>
    public static bool Holds(Location location) => location.BlockedReason?.StartsWith(BlockPrefix, StringComparison.Ordinal) == true;

    public int CountedLocations => Locations.Count(l => l.IsCounted);

    public CountLocation? Location(string code) => Locations.FirstOrDefault(l => l.Code == code);

    /// <summary>Produsele numărate care diferă de ce era, raft cu raft.</summary>
    public IReadOnlyList<(string Location, CountLine Line)> Differences =>
    [
        .. Locations.SelectMany(location => location.Lines
            .Where(line => line.Counted is { } counted && counted != line.Expected)
            .Select(line => (location.Code, line))),
    ];
}
