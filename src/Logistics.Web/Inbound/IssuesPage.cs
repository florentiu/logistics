using Logistics.Domain.Inbound;
using Logistics.Web.Search;
using Logistics.Web.Shell;

namespace Logistics.Web.Inbound;

/// <summary>Avizele cu diferențe deschise, în ordinea recepției, pe pagini.</summary>
/// <param name="Arrivals">Avizele paginii, dintre cele care se potrivesc cu căutarea.</param>
/// <param name="Total">Câte avize au diferențe deschise, fără căutare.</param>
/// <param name="Query">Ce s-a căutat.</param>
/// <param name="Pager">Paginarea avizelor găsite.</param>
public sealed record IssuesPage(IReadOnlyList<Arrival> Arrivals, int Total, string Query, Pager Pager)
{
    /// <summary>Avizele după număr, furnizor sau un produs cu diferențe, pe pagina din adresa cererii.</summary>
    public static IssuesPage Of(IReadOnlyList<Arrival> arrivals, string query, HttpRequest request)
    {
        var needle = AppSearch.Normalize(query);
        IReadOnlyList<Arrival> found =
        [
            .. arrivals.Where(arrival => needle.Length == 0
                || AppSearch.Normalize($"{arrival.Number} {arrival.Supplier}").Contains(needle, StringComparison.Ordinal)
                || arrival.Lines.Any(line => line.HasIssue
                    && AppSearch.Normalize($"{line.Code} {line.Name}").Contains(needle, StringComparison.Ordinal))),
        ];
        var pager = Pager.For(request, found.Count);

        return new IssuesPage(pager.OnPage(found), arrivals.Count, query, pager);
    }
}
