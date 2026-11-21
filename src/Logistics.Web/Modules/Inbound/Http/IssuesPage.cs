using Logistics.Inbound;
using Logistics.Web.Search;

namespace Logistics.Web.Modules.Inbound.Http;

/// <summary>Avizele cu diferențe deschise, în ordinea recepției.</summary>
public sealed record IssuesPage(IReadOnlyList<Arrival> Arrivals, int Total, string Query)
{
    public static IssuesPage Of(IReadOnlyList<Arrival> arrivals, string query)
    {
        var needle = AppSearch.Normalize(query);
        if (needle.Length == 0)
        {
            return new IssuesPage(arrivals, arrivals.Count, query);
        }

        IReadOnlyList<Arrival> shown =
        [
            .. arrivals.Where(arrival => AppSearch.Normalize($"{arrival.Number} {arrival.Supplier}").Contains(needle, StringComparison.Ordinal)
                || arrival.Lines.Any(line => line.HasIssue
                    && AppSearch.Normalize($"{line.Code} {line.Name}").Contains(needle, StringComparison.Ordinal))),
        ];
        return new IssuesPage(shown, arrivals.Count, query);
    }
}
