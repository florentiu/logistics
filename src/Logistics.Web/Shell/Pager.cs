using System.Globalization;
using Logistics.Domain.Shared;
using Microsoft.Extensions.Primitives;

namespace Logistics.Web.Shell;

/// <summary>
/// Paginarea unei liste, desenată de <c>Views/Shared/_Pagination.cshtml</c>: pagina cerută (cel
/// mult ultima), numerele care se văd și adresele lor. Adresele păstrează filtrele din adresa
/// paginii; doar <c>page</c> se schimbă.
/// </summary>
public sealed class Pager
{
    /// <summary>Câte pagini se văd de fiecare parte a celei curente.</summary>
    public const int OnEachSide = 2;

    /// <summary>Câte rânduri are pagina unei liste care nu lasă omul să aleagă (Comenzi lasă).</summary>
    public const int DefaultPerPage = 50;

    private readonly string path;
    private readonly IReadOnlyList<KeyValuePair<string, string?>> filters;

    /// <param name="page">Pagina cerută; una după ultima devine ultima.</param>
    /// <param name="perPage">Câte rânduri are o pagină.</param>
    /// <param name="total">Câte rânduri are lista, pe toate paginile.</param>
    /// <param name="path">Adresa listei, fără query (<c>/orders</c>).</param>
    /// <param name="query">Parametrii adresei de acum, în ordine (filtrele, pagina).</param>
    public Pager(int page, int perPage, int total, string path, IEnumerable<KeyValuePair<string, StringValues>> query)
    {
        PerPage = perPage;
        Total = total;
        Page = Math.Clamp(page, 1, LastPage);
        this.path = path;
        filters = [.. query.Where(p => p.Key != "page").SelectMany(p => p.Value.Select(v => KeyValuePair.Create(p.Key, v)))];
    }

    public int Page { get; }

    public int PerPage { get; }

    public int Total { get; }

    /// <summary>Ultima pagină (o listă goală are una).</summary>
    public int LastPage => Math.Max((Total + PerPage - 1) / PerPage, 1);

    /// <summary>De unde începe pagina în listă.</summary>
    public long Offset => (long)(Page - 1) * PerPage;

    public bool OnFirstPage => Page == 1;

    public bool HasMorePages => Page < LastPage;

    /// <summary>Are rost paginarea? (Nu, când lista încape pe o pagină.)</summary>
    public bool HasPages => LastPage > 1;

    /// <summary>Al câtelea rând al listei e primul din pagină și al câtelea ultimul („51–100”), într-o listă cu rânduri.</summary>
    public string Range => $"{RomanianFormat.Count(Offset + 1)}–{RomanianFormat.Count(Math.Min(Offset + PerPage, Total))}";

    /// <summary>
    /// Numerele paginilor care se văd, cu „…” (null) unde lipsesc: prima, ultima și câte
    /// <see cref="OnEachSide"/> de fiecare parte a celei curente. Unde lipsește o singură pagină,
    /// se vede numărul ei, nu „…”.
    /// </summary>
    public IReadOnlyList<int?> Elements
    {
        get
        {
            var shown = new SortedSet<int> { 1, LastPage };
            for (var page = Math.Max(1, Page - OnEachSide); page <= Math.Min(LastPage, Page + OnEachSide); page++)
            {
                shown.Add(page);
            }

            var elements = new List<int?>();
            var previous = 0;
            foreach (var page in shown)
            {
                if (page - previous == 2)
                {
                    elements.Add(page - 1);
                }
                else if (page - previous > 2)
                {
                    elements.Add(null);
                }
                elements.Add(page);
                previous = page;
            }

            return elements;
        }
    }

    /// <summary>Rândurile paginii, dintr-o listă citită întreagă (cu <see cref="Total"/> rânduri).</summary>
    public IReadOnlyList<T> OnPage<T>(IReadOnlyList<T> rows) => [.. rows.Skip(checked((int)Offset)).Take(PerPage)];

    /// <summary>
    /// Paginarea unei liste de <paramref name="total"/> rânduri, câte <see cref="DefaultPerPage"/> pe
    /// pagină, pe adresa cererii: pagina din <c>?page=</c>, iar celelalte pagini cu filtrele ei.
    /// </summary>
    public static Pager For(HttpRequest request, int total) =>
        new(CurrentPage(request), DefaultPerPage, total, (request.PathBase + request.Path).ToString(), request.Query);

    /// <summary>Pagina din adresă (<c>?page=</c>): un număr întreg de la 1 în sus, altfel 1.</summary>
    public static int CurrentPage(HttpRequest request) =>
        int.TryParse(request.Query["page"], NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page >= 1 ? page : 1;

    /// <summary>Adresa paginii date (între prima și ultima): filtrele adresei de acum, în ordinea lor, apoi <c>page</c>.</summary>
    public string Url(int page) =>
        path + QueryString.Create([.. filters, KeyValuePair.Create("page", (string?)Math.Clamp(page, 1, LastPage).ToString(CultureInfo.InvariantCulture))]);
}
