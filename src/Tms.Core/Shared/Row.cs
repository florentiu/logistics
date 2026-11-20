using System.Globalization;

namespace Tms.Shared;

/// <summary>
/// Un rând din baza firmei, coloană → valoare (cum îl dă Dapper), sau un rând din datele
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

    private object Required(string column) =>
        this[column] ?? throw new KeyNotFoundException($"Rândul nu are o valoare în coloana „{column}”.");

    private static FormatException Unexpected(string column, object value, string expected) =>
        new($"Coloana „{column}” are {value.GetType().Name}, nu {expected}.");
}
