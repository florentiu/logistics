using Logistics.Web.Shell;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Paginarea: paginile care se văd (prima, ultima și două de fiecare parte a celei curente),
/// adresele lor (cu filtrele păstrate), pagina din adresă și rândurile paginii dintr-o listă întreagă.
/// </summary>
public sealed class PagerTest
{
    [Theory]
    [InlineData(1, 1, "1")]
    [InlineData(1, 7, "1 2 3 … 7")]
    [InlineData(4, 7, "1 2 3 4 5 6 7")] // unde ar lipsi o singură pagină, se vede numărul ei
    [InlineData(7, 30, "1 … 5 6 7 8 9 … 30")] // la mijloc: două de fiecare parte
    [InlineData(28, 30, "1 … 26 27 28 29 30")]
    [InlineData(99, 30, "1 … 28 29 30")] // după ultima: ultima
    public void TheCurrentPageHasTwoOnEachSide(int page, int lastPage, string expected)
    {
        var pager = new Pager(page, 20, lastPage * 20, "/orders", []);

        Assert.Equal(lastPage, pager.LastPage);
        Assert.Equal(expected, string.Join(' ', pager.Elements.Select(e => e?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "…")));
    }

    [Fact]
    public void TheEdgesOfTheListAreKnown()
    {
        var only = new Pager(1, 20, 20, "/orders", []);
        Assert.Equal((1, false, true, false), (only.LastPage, only.HasPages, only.OnFirstPage, only.HasMorePages));
        Assert.Equal(1, new Pager(1, 20, 0, "/orders", []).LastPage); // o listă goală are o pagină

        var middle = new Pager(2, 20, 41, "/orders", []);
        Assert.Equal((3, true, false, true, 20L), (middle.LastPage, middle.HasPages, middle.OnFirstPage, middle.HasMorePages, middle.Offset));

        var past = new Pager(9, 20, 41, "/orders", []); // după ultima: ultima pagină
        Assert.Equal((3, false, 40L), (past.Page, past.HasMorePages, past.Offset));
    }

    [Fact]
    public void ALinkKeepsTheFiltersAndOnlyChangesThePage()
    {
        var query = new Dictionary<string, StringValues> { ["date"] = "2026-11-17", ["page"] = "2", ["q"] = "Ion Pop", ["zone"] = new(["a", "b"]) };
        var pager = new Pager(2, 20, 100, "/orders", query);

        Assert.Equal("/orders?date=2026-11-17&q=Ion%20Pop&zone=a&zone=b&page=3", pager.Url(3));
        Assert.Equal("/orders?date=2026-11-17&q=Ion%20Pop&zone=a&zone=b&page=1", pager.Url(0));
        Assert.Equal("/orders?date=2026-11-17&q=Ion%20Pop&zone=a&zone=b&page=5", pager.Url(9)); // cel mult ultima
        Assert.Equal("/orders?page=2", new Pager(1, 20, 100, "/orders", []).Url(2));
    }

    [Fact]
    public void APageTakesItsRowsFromTheWholeList()
    {
        IReadOnlyList<int> rows = [.. Enumerable.Range(1, 1_051)];

        var middle = new Pager(2, 50, rows.Count, "/warehouse", []);
        Assert.Equal(Enumerable.Range(51, 50), middle.OnPage(rows));
        Assert.Equal("51–100", middle.Range);

        var last = new Pager(99, 50, rows.Count, "/warehouse", []); // după ultima: ultima
        Assert.Equal([1_051], last.OnPage(rows));
        Assert.Equal("1.051–1.051", last.Range);

        Assert.Empty(new Pager(1, 50, 0, "/warehouse", []).OnPage(Array.Empty<int>()));
    }

    [Fact]
    public void APagerForARequestUsesItsAddress()
    {
        var context = new DefaultHttpContext();
        context.Request.PathBase = "/logistics";
        context.Request.Path = "/warehouse/moves";
        context.Request.QueryString = new QueryString("?date=2026-11-18&page=2&kind=receipt");

        var pager = Pager.For(context.Request, 120);

        Assert.Equal((2, Pager.DefaultPerPage, 120, 3), (pager.Page, pager.PerPage, pager.Total, pager.LastPage));
        Assert.Equal("/logistics/warehouse/moves?date=2026-11-18&kind=receipt&page=3", pager.Url(3));
    }

    [Theory]
    [InlineData("?page=3", 3)]
    [InlineData("", 1)]
    [InlineData("?page=0", 1)]
    [InlineData("?page=-2", 1)]
    [InlineData("?page=+3", 1)]
    [InlineData("?page=doi", 1)]
    [InlineData("?page=2.5", 1)]
    public void ThePageComesFromTheAddress(string query, int page)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);

        Assert.Equal(page, Pager.CurrentPage(context.Request));
    }
}
