namespace Logistics.Planning.Domain;

/// <summary>Pe unde a fost confirmată o comandă: coloana („flota”, „platforma” …) și motivul.</summary>
public sealed record ConfirmedLane(string Lane, string Reason);
