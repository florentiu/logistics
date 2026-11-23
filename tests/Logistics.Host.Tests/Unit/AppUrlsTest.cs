using System.Globalization;
using Logistics.Host.Infrastructure;
using Logistics.Platform.Http;
using Logistics.Tests.Support;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Logistics.Host.Tests.Unit;

/// <summary>Adresele complete (codurile QR de pe foi) și ziua din <c>?date=</c>.</summary>
public sealed class AppUrlsTest
{
    [Fact]
    public void AnAddressComesFromTheRequest()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("depozit.example.com");
        context.Request.PathBase = "/logistics";

        Assert.Equal("https://depozit.example.com/logistics/labels/parcel/CMD-1/1", Urls(context, null).To("labels/parcel/CMD-1/1").AbsoluteUri);
    }

    [Fact]
    public void WithoutARequestTheAddressComesFromTheSettings()
    {
        Assert.Equal("https://logistics.example.com/labels/order/CMD-1", Urls(null, "https://logistics.example.com/").To("/labels/order/CMD-1").AbsoluteUri);
        Assert.Equal("http://localhost/labels", Urls(null, null).To("labels").AbsoluteUri);
    }

    [Theory]
    [InlineData("?date=2026-11-20", "2026-11-20")]
    [InlineData("", "2026-11-19")] // mâine
    [InlineData("?date=ieri", "2026-11-19")]
    [InlineData("?date=2026-02-30", "2026-11-19")] // o zi care nu există
    public void TheDayIsTheOneAskedForOrTomorrow(string query, string day)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);
        FakeTimeProvider clock = TestClock.At(TestData.Now); // 18.11.2026, 17:00

        Assert.Equal(DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture), context.Request.DeliveryDay(clock));
    }

    [Fact]
    public void AfterMidnightTomorrowFollowsTheRomanianDay()
    {
        var context = new DefaultHttpContext();
        FakeTimeProvider clock = TestClock.At(new DateTime(2026, 11, 19, 0, 30, 0)); // în UTC e încă 18.11, 22:30

        Assert.Equal(new DateOnly(2026, 11, 20), context.Request.DeliveryDay(clock));
    }

    private static AppUrls Urls(HttpContext? context, string? setting) =>
        new(
            new HttpContextAccessor { HttpContext = context },
            new ConfigurationBuilder().AddInMemoryCollection(setting is null ? [] : new Dictionary<string, string?> { [AppUrls.Setting] = setting }).Build());
}
