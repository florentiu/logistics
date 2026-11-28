using Logistics.Web.Accounts;
using Logistics.Web.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Logistics.Web.Tests.Unit;

/// <summary>Adresele complete: ale paginilor din aplicația React (codurile QR de pe foi) și ale API-ului (webhook-urile).</summary>
public sealed class UrlsTest
{
    [Fact]
    public void APageIsInTheReactApp()
    {
        var pages = new AppPages(Settings(Frontend.Setting, "https://app.example.com"));

        Assert.Equal("https://app.example.com/labels/parcel/CMD-1/1", pages.To("labels/parcel/CMD-1/1").AbsoluteUri);
        Assert.Equal("https://app.example.com/labels/order/CMD-1", pages.To("/labels/order/CMD-1").AbsoluteUri);
    }

    [Fact]
    public void WithoutTheAppAddressOnlyMakingAPageFails()
    {
        var pages = new AppPages(Settings(Frontend.Setting, null)); // ca la comenzile din terminal: se face fără adresă

        Assert.Throws<InvalidOperationException>(() => pages.To("labels"));
    }

    [Fact]
    public void AnApiAddressComesFromTheRequest()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("api.example.com");
        context.Request.PathBase = "/logistics";

        Assert.Equal("https://api.example.com/logistics/webhooks/innoship/abc", Api(context, null).To("webhooks/innoship/abc").AbsoluteUri);
    }

    [Fact]
    public void WithoutARequestTheApiAddressComesFromTheSettings()
    {
        Assert.Equal("https://api.example.com/webhooks/innoship/abc", Api(null, "https://api.example.com/").To("/webhooks/innoship/abc").AbsoluteUri);
        Assert.Equal("http://localhost/webhooks", Api(null, null).To("webhooks").AbsoluteUri);
    }

    private static ApiUrls Api(HttpContext? context, string? setting) =>
        new(new HttpContextAccessor { HttpContext = context }, Settings(ApiUrls.Setting, setting));

    private static IConfiguration Settings(string key, string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection(value is null ? [] : new Dictionary<string, string?> { [key] = value }).Build();
}
