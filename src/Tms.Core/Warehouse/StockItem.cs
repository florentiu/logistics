namespace Tms.Warehouse;

/// <summary>Cât e dintr-un produs într-o locație, de când (ultima intrare sau ieșire).</summary>
public sealed record StockItem(string Location, string ProductCode, string ProductName, string Unit, double Quantity, DateTimeOffset Since);
