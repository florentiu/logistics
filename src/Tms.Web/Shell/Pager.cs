using System.Globalization;
using System.Text;

namespace Tms.Web.Shell;

/// <summary>
/// Paginarea unei liste (în Laravel: <c>paginate()</c> cu <c>withQueryString()</c> și
/// <c>onEachSide(2)</c>, desenată de <c>Views/Shared/_Pagination.cshtml</c>). Adresele păstrează
/// filtrele din adresa paginii, doar <c>page</c> se schimbă.
/// </summary>
public sealed class Pager
{
    /// <summary>Câte pagini se văd de fiecare parte a celei curente.</summary>
    public const int OnEachSide = 2;

    private readonly string path;
    private readonly IReadOnlyList<KeyValuePair<string, string?>> query;

    /// <param name="page">Pagina cerută (poate fi după ultima: lista e goală).</param>
    /// <param name="perPage">Câte rânduri are o pagină.</param>
    /// <param name="total">Câte rânduri are lista, pe toate paginile.</param>
    /// <param name="path">Adresa listei, fără query (<c>/orders</c>).</param>
    /// <param name="query">Parametrii adresei de acum, în ordine (filtrele, pagina).</param>
    public Pager(int page, int perPage, int total, string path, IEnumerable<KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> query)
    {
        Page = page;
        PerPage = perPage;
        Total = total;
        this.path = path;
        this.query = [.. query.SelectMany(p => p.Value.Select(v => KeyValuePair.Create(p.Key, v)))];
    }

    public int Page { get; }

    public int PerPage { get; }

    public int Total { get; }

    public int LastPage => Math.Max((Total + PerPage - 1) / PerPage, 1);

    /// <summary>De unde începe pagina în listă.</summary>
    public long Offset => (long)(Page - 1) * PerPage;

    public bool OnFirstPage => Page <= 1;

    public bool HasMorePages => Page < LastPage;

    /// <summary>Are rost paginarea? (Nu, pe singura pagină a listei.)</summary>
    public bool HasPages => Page != 1 || HasMorePages;

    /// <summary>
    /// Ce se vede între săgeți: numerele paginilor și „...” (null) unde lipsesc. Cu puține pagini,
    /// toate; altfel începutul, cele din jurul paginii curente și sfârșitul (ca <c>UrlWindow</c>).
    /// </summary>
    public IReadOnlyList<int?> Elements
    {
        get
        {
            var last = LastPage;
            if (last < (OnEachSide * 2) + 8)
            {
                return [.. Pages(1, last)];
            }

            var window = OnEachSide + 4;
            if (Page <= window)
            {
                return [.. Pages(1, window + OnEachSide), null, last - 1, last];
            }
            if (Page > last - window)
            {
                return [1, 2, null, .. Pages(last - (window + (OnEachSide - 1)), last)];
            }

            return [1, 2, null, .. Pages(Page - OnEachSide, Page + OnEachSide), null, last - 1, last];
        }
    }

    /// <summary>
    /// Pagina din adresa (<c>?page=</c>): un număr întreg de la 1 în sus, altfel 1. Spațiile de la
    /// capete nu contează (ca <c>FILTER_VALIDATE_INT</c>; „+” din adresă e un spațiu).
    /// </summary>
    public static int CurrentPage(HttpRequest request) =>
        int.TryParse(request.Query["page"].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1 ? page : 1;

    /// <summary>Adresa paginii date, cu aceiași parametri; <c>page</c> își păstrează locul sau vine la sfârșit.</summary>
    public string Url(int page)
    {
        var value = Math.Max(page, 1).ToString(CultureInfo.InvariantCulture);
        var parameters = new List<KeyValuePair<string, string?>>();
        var placed = false;
        foreach (var (key, given) in query)
        {
            if (key == "page")
            {
                if (!placed)
                {
                    parameters.Add(KeyValuePair.Create(key, (string?)value));
                    placed = true;
                }
                continue;
            }
            parameters.Add(KeyValuePair.Create(key, given));
        }
        if (!placed)
        {
            parameters.Add(KeyValuePair.Create("page", (string?)value));
        }

        var url = new StringBuilder(path).Append('?');
        url.AppendJoin('&', parameters.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value ?? "")));

        return url.ToString();
    }

    private static IEnumerable<int?> Pages(int from, int to) => Enumerable.Range(from, to - from + 1).Select(p => (int?)p);
}
