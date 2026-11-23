using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Logistics.Shipping.Infrastructure;

/// <summary>
/// Urmărirea periodică a expedierilor, în aplicație: la fiecare 15 minute, o rulare după alta
/// (niciodată două deodată). Intervalul se schimbă din <c>Logistics:Shipping:TrackEveryMinutes</c>;
/// 0 o oprește (de exemplu pe o a doua instanță a aplicației).
/// </summary>
public sealed partial class ShipmentTracking(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<ShipmentTracking> logger) : BackgroundService
{
    public const string Setting = "Logistics:Shipping:TrackEveryMinutes";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = configuration.GetValue(Setting, 15);
        if (minutes <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var outcome = await scope.ServiceProvider.GetRequiredService<ShipmentTracker>().TrackAsync(stoppingToken).ConfigureAwait(false);
                switch (outcome.Result)
                {
                    case TrackingResult.Tracked:
                        Tracked(logger, outcome.Message);
                        break;
                    case TrackingResult.CarrierUnavailable:
                        CarrierUnavailable(logger, outcome.Message);
                        break;
                    case TrackingResult.ModuleDisabled:
                        break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Failed(logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Urmărirea expedierilor nu a mers; se încearcă din nou la următoarea rulare.")]
    private static partial void Failed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Urmărirea expedierilor: {Message}")]
    private static partial void Tracked(ILogger logger, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Urmărirea expedierilor: {Message}")]
    private static partial void CarrierUnavailable(ILogger logger, string message);
}
