using System.Text.Json.Nodes;

namespace Logistics.Platform.Search;

/// <summary>
/// Ceva în care caută căutarea aplicației (Ctrl K): comenzile, expedierile, vehiculele. Le dau
/// modulele (<see cref="Modules.Module.Search"/>); fiecare sursă e un grup de rezultate.
/// </summary>
public interface ISearchSource
{
    /// <summary>Numele grupului de rezultate („Comenzi”).</summary>
    string Title { get; }

    /// <summary>Ce se potrivește cu textul căutat (curățat, cel puțin <see cref="AppSearch.MinLength"/> caractere), cel mai potrivit întâi; cel mult <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<SearchHit>> FindAsync(string query, int limit, CancellationToken cancellationToken = default);
}

/// <summary>
/// Un rezultat: codul sau numele lui (titlul), un rând de detalii, o notă scurtă în dreapta
/// (data, starea) și pagina care îl arată, relativ la aplicație („orders?date=2026-11-12&amp;q=CMD-30017”).
/// </summary>
public sealed record SearchHit(string Title, string Url, string Detail = "", string Hint = "")
{
    public JsonObject ToJson() => new() { ["title"] = Title, ["detail"] = Detail, ["hint"] = Hint, ["url"] = Url };
}

/// <summary>Rezultatele unei surse de căutare („Comenzi” și ce s-a găsit în ele).</summary>
public sealed record SearchGroup(string Title, IReadOnlyList<SearchHit> Hits)
{
    /// <summary>Are un rezultat al cărui titlu începe cu textul căutat (un cod scris întreg sau de la început)?</summary>
    public bool StartsWith(string query)
    {
        var needle = AppSearch.Normalize(query);

        return Hits.Any(hit => AppSearch.Normalize(hit.Title).StartsWith(needle, StringComparison.Ordinal));
    }

    public JsonObject ToJson() => new() { ["title"] = Title, ["hits"] = new JsonArray([.. Hits.Select(h => (JsonNode?)h.ToJson())]) };
}
