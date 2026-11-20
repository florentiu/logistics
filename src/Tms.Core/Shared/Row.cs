using System.Globalization;
using System.Text.Json;

namespace Tms.Shared;

/// <summary>
/// Un rând din baza de date, coloană → valoare (cum îl dă Dapper), sau un rând din datele
/// de test. Domeniul îl citește în <c>FromRow</c> și îl transformă în obiecte; mai departe
/// nu circulă rânduri, doar obiecte.
/// </summary>
/// <remarks>
/// Conversiile sunt cele de la citirea unei coloane: un număr salvat ca text („430”)
/// se citește ca număr, iar unul cu zecimale se taie la întreg.
/// </remarks>
public sealed class Row(IReadOnlyDictionary<string, object?> values)
{
    /// <summary>Valoarea coloanei, sau null dacă lipsește ori e NULL.</summary>
    public object? this[string column] =>
        values.TryGetValue(column, out var value) && value is not DBNull ? value : null;

    /// <summary>Coloana există și are o valoare (nu e NULL).</summary>
    public bool Has(string column) => this[column] is not null;

    public string GetString(string column) => Required(column) switch
    {
        string text => text,
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        var value => value.ToString() ?? "",
    };

    public string? GetStringOrNull(string column) => Has(column) ? GetString(column) : null;

    public int GetInt32(string column) => Required(column) switch
    {
        int number => number,
        long number => checked((int)number),
        short number => number,
        decimal number => (int)decimal.Truncate(number),
        double number => checked((int)Math.Truncate(number)),
        bool flag => flag ? 1 : 0,
        string text => int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture),
        var value => throw Unexpected(column, value, "un număr întreg"),
    };

    public double GetDouble(string column) => Required(column) switch
    {
        double number => number,
        float number => number,
        decimal number => (double)number,
        int number => number,
        long number => number,
        short number => number,
        string text => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture),
        var value => throw Unexpected(column, value, "un număr"),
    };

    /// <summary>O oră din bază (ora României, fără fus): timestamp, sau text „2026-11-18 14:05:00”.</summary>
    public DateTime GetDateTime(string column) => Required(column) switch
    {
        DateTime time => DateTime.SpecifyKind(time, DateTimeKind.Unspecified),
        string text => DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.None),
        var value => throw Unexpected(column, value, "o dată"),
    };

    /// <summary>
    /// O coloană JSON (text, jsonb sau deja citită), ca element care nu se mai schimbă; null
    /// dacă e NULL sau nu e JSON.
    /// </summary>
    public JsonElement? GetJsonOrNull(string column)
    {
        switch (this[column])
        {
            case JsonElement element:
                return element.Clone();
            case JsonDocument document:
                return document.RootElement.Clone();
            case string text:
                try
                {
                    using var parsed = JsonDocument.Parse(text);
                    return parsed.RootElement.Clone();
                }
                catch (JsonException)
                {
                    return null;
                }
            default:
                return null;
        }
    }

    private object Required(string column) =>
        this[column] ?? throw new KeyNotFoundException($"Rândul nu are o valoare în coloana „{column}”.");

    private static FormatException Unexpected(string column, object value, string expected) =>
        new($"Coloana „{column}” are {value.GetType().Name}, nu {expected}.");
}
