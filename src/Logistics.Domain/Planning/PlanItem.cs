namespace Logistics.Domain.Planning;

/// <summary>
/// Un rând al unui plan confirmat, așa cum a rămas: comanda, coloana pe care pleacă
/// („flota”, transportatorul), mașina și a câta oprire e pe cursa ei (la flotă).
/// </summary>
public sealed record PlanItem(string OrderNumber, string Lane, string? VehicleId, int? Stop);
