namespace Logistics.Domain.Orders;

/// <summary>Un produs de cules dintr-o comandă: codul lui din ERP (SKU), numele și cantitatea.</summary>
public sealed record OrderProduct(string Sku, string Name, decimal Quantity);
