using System.Globalization;
using Logistics.Infrastructure.Shipping;
using Logistics.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Tests.Unit;

/// <summary>Urmărirea periodică, ca serviciu al aplicației: pornirea și oprirea ei.</summary>
public sealed class ShipmentTrackingTest
{
    [Fact]
    public async Task TheAppCanStopItTwiceAndAfterDisposingIt()
    {
        // ASP.NET Core o oprește din RunAsync, care apoi o și eliberează, și încă o dată din cine a
        // pornit aplicația (în teste, WebApplicationFactory), în orice ordine: oprirea merge oricând
        using var services = new ServiceCollection().BuildServiceProvider();
        var tracking = new ShipmentTracking(
            services.GetRequiredService<IServiceScopeFactory>(),
            Settings(minutes: 15),
            TestClock.At(new DateTime(2026, 11, 18, 17, 0, 0)),
            NullLogger<ShipmentTracking>.Instance);

        await tracking.StartAsync(TestContext.Current.CancellationToken);
        await tracking.StopAsync(TestContext.Current.CancellationToken);
        tracking.Dispose();

        await tracking.StopAsync(TestContext.Current.CancellationToken);
    }

    private static IConfiguration Settings(int minutes) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [ShipmentTracking.Setting] = minutes.ToString(CultureInfo.InvariantCulture) })
        .Build();
}
