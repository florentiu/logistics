using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Tms.Shared;

/// <summary>
/// Textele scrise și tăiate la fel ca în aplicația PHP: ce se salvează din formulare și ce
/// apare în mesaje trebuie să rămână același.
/// </summary>
public static partial class Texts
{
    /// <summary>
    /// Textul arată ca un număr (is_numeric din PHP): spații la capete, semn, zecimale cu punct,
    /// exponent („9.5”, „ 20”, „1e3”; nu „9,5”, „NaN” sau „Infinity”).
    /// </summary>
    public static bool IsNumeric(string text) => NumericText().IsMatch(text);
    /// <summary>Spațiile pe care le taie <see cref="Trim"/>: spațiu, tab, rânduri noi, NUL, tab vertical.</summary>
    private static readonly char[] Blanks = [' ', '\t', '\n', '\r', '\0', '\v'];

    /// <summary>Fără spațiile de la capete (doar spațiile ASCII, nu și cele Unicode, ca trim din PHP).</summary>
    public static string Trim(string text) => text.Trim(Blanks);

    /// <summary>Primele <paramref name="max"/> caractere, numărate ca litere (o literă cu diacritice sau un emoji e una).</summary>
    public static string Left(string text, int max)
    {
        var builder = new StringBuilder();
        var count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (count++ == max)
            {
                break;
            }
            builder.Append(rune.ToString());
        }

        return builder.ToString();
    }

    /// <summary>Câte litere are textul (un emoji e una, nu două).</summary>
    public static int Length(string text) => text.EnumerateRunes().Count();

    /// <summary>
    /// Un număr ca text, pentru oameni și pentru mesaje: întreg fără zecimale (5 → „5”), altfel
    /// cu 14 cifre semnificative (2.5 → „2.5”, 0.1 + 0.2 → „0.3”).
    /// </summary>
    public static string Number(double value)
    {
        var text = value.ToString("G14", CultureInfo.InvariantCulture);
        var e = text.IndexOf('E', StringComparison.Ordinal);
        if (e < 0)
        {
            return text;
        }
        var mantissa = text[..e].Contains('.', StringComparison.Ordinal) ? text[..e] : text[..e] + ".0";
        var exponent = int.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        return $"{mantissa}E{(exponent < 0 ? '-' : '+')}{Math.Abs(exponent)}";
    }

    [GeneratedRegex(@"^[ \t\n\r\v\f]*[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?[ \t\n\r\v\f]*$")]
    private static partial Regex NumericText();

    /// <summary>Doar litere ASCII mari („b 214 mkd” → „B 214 MKD”); literele cu diacritice rămân cum sunt.</summary>
    public static string UpperAscii(string text) =>
        string.Create(text.Length, text, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = source[i] is >= 'a' and <= 'z' ? (char)(source[i] - 32) : source[i];
            }
        });
}
