using Logistics.Domain.Shared;

namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Configurația nu se poate salva sau publica: o regulă încălcată (<see cref="Issues"/>, cu câmpul
/// fiecăreia) sau locații scoase care au încă marfă (<see cref="InUse"/>).
/// </summary>
public sealed class InvalidLayoutException : DomainException
{
    public InvalidLayoutException()
    {
    }

    public InvalidLayoutException(string message)
        : base(message)
    {
    }

    public InvalidLayoutException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public InvalidLayoutException(string message, IReadOnlyList<LayoutIssue> issues, IReadOnlyList<LocationInUse>? inUse = null)
        : base(message)
    {
        Issues = issues;
        InUse = inUse ?? [];
    }

    public IReadOnlyList<LayoutIssue> Issues { get; } = [];

    public IReadOnlyList<LocationInUse> InUse { get; } = [];
}

/// <summary>O regulă încălcată: câmpul din document (<c>Racks[3]</c>) și mesajul pentru om.</summary>
public sealed record LayoutIssue(string Field, string Message);
