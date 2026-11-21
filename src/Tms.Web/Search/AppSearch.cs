using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Tms.Web.Modules;

namespace Tms.Web.Search;

/// <summary>
/// Căutarea aplicației (Ctrl K): același text în sursele modulelor pornite. Fiecare sursă e un
/// grup. Grupurile în care un rezultat începe cu textul căutat (un cod: comandă, AWB, număr
/// auto) vin primele; altfel rămân în ordinea modulelor.
/// </summary>
/// <remarks>În Laravel: <c>App\Search\Search</c> (clasa nu poate purta numele namespace-ului).</remarks>
public sealed partial class AppSearch(EnabledModules modules, IServiceProvider services)
{
    /// <summary>Sub atâtea caractere nu căutăm (ar potrivi aproape orice).</summary>
    public const int MinLength = 2;

    /// <summary>Cât din text păstrăm: un cod sau un nume, nu un paragraf.</summary>
    public const int MaxLength = 80;

    /// <summary>Câte rezultate pe sursă.</summary>
    public const int Limit = 5;

    /// <summary>Doar sursele cu rezultate.</summary>
    public async Task<IReadOnlyList<SearchGroup>> FindAsync(string query, CancellationToken cancellationToken = default)
    {
        query = Clean(query);
        if (query.Length < MinLength)
        {
            return [];
        }

        List<SearchGroup> groups = [];
        foreach (var type in await modules.SearchSourcesAsync(cancellationToken).ConfigureAwait(false))
        {
            var source = (ISearchSource)services.GetRequiredService(type);
            var hits = (await source.FindAsync(query, Limit, cancellationToken).ConfigureAwait(false)).Take(Limit).ToList();
            if (hits.Count > 0)
            {
                groups.Add(new SearchGroup(source.Title, hits));
            }
        }

        return [.. groups.OrderByDescending(g => g.StartsWith(query))]; // OrderByDescending e stabil: în rest, ordinea surselor
    }

    /// <summary>Textul căutat: fără spații în plus, cel mult <see cref="MaxLength"/> caractere (tăiat între litere, nu în mijlocul uneia).</summary>
    public static string Clean(string query)
    {
        var text = new StringInfo(Spaces().Replace(query, " ").Trim());

        return text.LengthInTextElements <= MaxLength ? text.String : text.SubstringByTextElements(0, MaxLength);
    }

    /// <summary>
    /// Forma în care se compară: litere mici, fără diacritice, fără spații și cratime („B 01-TMS”
    /// și „b01tms” sunt același număr auto).
    /// </summary>
    public static string Normalize(string text)
    {
        var plain = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(c);
            }
        }

        return Separators().Replace(plain.ToString().ToLowerInvariant(), "");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\s\-]+")]
    private static partial Regex Separators();
}
