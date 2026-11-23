namespace Logistics.Domain.Planning;

/// <summary>Pe unde a fost confirmată o comandă: coloana („flota”, „platforma” …) și motivul.</summary>
public sealed record ConfirmedLane(string Lane, string Reason);
