using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Tms.Web.Shell;

namespace Tms.Web.Tests.Unit;

/// <summary>
/// Paginarea, ca <c>paginate()->withQueryString()</c> și <c>onEachSide(2)</c> din Laravel:
/// paginile care se văd, adresele lor (cu filtrele păstrate) și pagina din adresă.
/// </summary>
public sealed class PagerTest
{
    [Theory]
    [InlineData(1, 11, "1 2 3 4 5 6 7 8 9 10 11")] // puține pagini: toate
    [InlineData(1, 12, "1 2 3 4 5 6 7 8 … 11 12")] // la început
    [InlineData(6, 30, "1 2 3 4 5 6 7 8 … 29 30")]
    [InlineData(7, 30, "1 2 … 5 6 7 8 9 … 29 30")] // la mijloc: două de fiecare parte
    [InlineData(24, 30, "1 2 … 22 23 24 25 26 … 29 30")]
    [InlineData(25, 30, "1 2 … 23 24 25 26 27 28 29 30")] // spre sfârșit
    [InlineData(99, 30, "1 2 … 23 24 25 26 27 28 29 30")] // după ultima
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

        var past = new Pager(9, 20, 41, "/orders", []); // după ultima: lista e goală, dar paginarea se vede
        Assert.Equal((true, false, 160L), (past.HasPages, past.HasMorePages, past.Offset));
    }

    [Fact]
    public void ALinkKeepsTheFiltersAndOnlyChangesThePage()
    {
        var query = new Dictionary<string, StringValues> { ["date"] = "2026-11-17", ["page"] = "2", ["q"] = "Ion Pop", ["zone"] = new(["a", "b"]) };
        var pager = new Pager(2, 20, 100, "/orders", query);

        Assert.Equal("/orders?date=2026-11-17&page=3&q=Ion%20Pop&zone=a&zone=b", pager.Url(3)); // „page” își păstrează locul
        Assert.Equal("/orders?date=2026-11-17&page=1&q=Ion%20Pop&zone=a&zone=b", pager.Url(0));
        Assert.Equal("/orders?page=2", new Pager(1, 20, 100, "/orders", []).Url(2)); // fără „page”: la sfârșit
    }

    [Theory]
    [InlineData("?page=3", 3)]
    [InlineData("?page=+3", 3)] // „+” e spațiu: „ 3”
    [InlineData("?page=%2B3", 3)]
    [InlineData("", 1)]
    [InlineData("?page=0", 1)]
    [InlineData("?page=-2", 1)]
    [InlineData("?page=doi", 1)]
    [InlineData("?page=2.5", 1)]
    public void ThePageComesFromTheAddress(string query, int page)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);

        Assert.Equal(page, Pager.CurrentPage(context.Request));
    }
}
