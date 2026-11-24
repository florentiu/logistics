namespace Logistics.Domain.Inbound;

/// <summary>
/// Un lot primit dintr-un produs, la recepție: numărul lotului de la furnizor (gol dacă nu are),
/// data expirării (null: nu expiră) și cât din marfa bună e din lotul ăsta.
/// </summary>
public sealed record LineBatch(string Number, DateOnly? Expires, decimal Quantity)
{
    /// <summary>Cel mai lung număr de lot (ca în stoc).</summary>
    public const int NumberMaxLength = 40;
}
