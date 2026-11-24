using System.Globalization;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Un lot din stoc: marfa unui produs dintr-o locație cu același număr de lot (de la furnizor; gol
/// dacă nu are), aceeași dată de expirare (null: nu expiră) și aceeași oră a recepției.
/// </summary>
public sealed record StockLot(
    string Location,
    string ProductCode,
    string ProductName,
    string Unit,
    string Batch,
    DateOnly? Expires,
    decimal Quantity,
    DateTimeOffset Since)
{
    /// <summary>Expirat la data dată (ziua expirării încă e bună).</summary>
    public bool IsExpired(DateOnly today) => Lots.IsExpired(Expires, today);
}

/// <summary>
/// Loturile: cum se scriu pentru om și în ce ordine pleacă din stoc. Întâi ce expiră mai repede
/// (FEFO), cele fără dată la urmă, apoi cea mai veche marfă (FIFO).
/// </summary>
public static class Lots
{
    /// <summary>Cel mai lung număr de lot.</summary>
    public const int BatchMaxLength = 40;

    /// <summary>„Expiră curând”: în atâtea zile.</summary>
    public const int SoonDays = 30;

    public static bool IsExpired(DateOnly? expires, DateOnly today) => expires is { } date && date < today;

    /// <summary>Expiră în cel mult <see cref="SoonDays"/> zile (și n-a expirat încă).</summary>
    public static bool IsSoon(DateOnly? expires, DateOnly today) => expires is { } date && date >= today && date <= today.AddDays(SoonDays);

    /// <summary>„12.03.2027”.</summary>
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>„lot L-123 · exp. 12.03.2027”, „lot L-123”, „exp. 12.03.2027” sau gol (fără lot).</summary>
    public static string Title(string batch, DateOnly? expires) =>
        string.Join(" · ", new[] { batch.Length > 0 ? $"lot {batch}" : null, expires is { } date ? $"exp. {Date(date)}" : null }.OfType<string>());

    /// <summary>Cheia de ordine FEFO: întâi data expirării (fără dată, la urmă), apoi ora recepției.</summary>
    public static (DateOnly Expires, DateTimeOffset Since) Order(DateOnly? expires, DateTimeOffset since) => (expires ?? DateOnly.MaxValue, since);
}
