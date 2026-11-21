using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tms.Orders;

/// <summary>
/// O linie de marfă din comandă, cum vine din ERP. Aplicația folosește codul produsului (pentru
/// culegere), numele, cantitatea și greutatea și valoarea (pragul UIT de pe foi); celelalte
/// câmpuri trimise de ERP rămân întocmai (<see cref="Other"/>).
/// </summary>
public sealed record OrderLine
{
    /// <summary>Codul produsului din depozit; fără el, linia nu se culege (servicii, comenzi fără nomenclator).</summary>
    public string? Sku { get; init; }

    /// <summary>Codul vamal (NC).</summary>
    public string? Cn { get; init; }

    public string? Name { get; init; }

    public double Qty { get; init; }

    public string? Unit { get; init; }

    public double? NetKg { get; init; }

    public double? GrossKg { get; init; }

    /// <summary>Valoarea fără TVA, în lei.</summary>
    public double? ValueLei { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; init; }
}
