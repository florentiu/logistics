using Logistics.Domain.Shipping;

namespace Logistics.Infrastructure.Shipping;

/// <summary>
/// Urmărirea periodică a expedierilor, în aplicație: la fiecare 15 minute de la pornire, o rulare după
/// alta (niciodată două deodată). Programul pornește odată cu aplicația; la oprire, rularea începută e
/// anulată și așteptată. Intervalul se schimbă din <c>Logistics:Shipping:TrackEveryMinutes</c>;
/// 0 o oprește (de exemplu pe o a doua instanță a aplicației).
/// </summary>
internal sealed partial class ShipmentTracking(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<ShipmentTracking> logger)
    : IHostedService, IDisposable
{
    public const string Setting = "Logistics:Shipping:TrackEveryMinutes";

    private readonly CancellationTokenSource stopping = new();
    private PeriodicTimer? schedule;
    private Task running = Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var minutes = configuration.GetValue(Setting, 15);
        if (minutes > 0)
        {
            schedule = new PeriodicTimer(TimeSpan.FromMinutes(minutes), clock);
            running = RunAsync(schedule, stopping.Token);
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await stopping.CancelAsync().ConfigureAwait(false);
        // rularea începută primește anularea; o așteptăm cât lasă oprirea aplicației
        await running.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    public void Dispose()
    {
        schedule?.Dispose();
        stopping.Dispose();
    }

    private async Task RunAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await TrackAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // aplicația se oprește
        }
    }

    private async Task TrackAsync(CancellationToken stoppingToken)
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
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Failed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Urmărirea expedierilor nu a mers; se încearcă din nou la următoarea rulare.")]
    private static partial void Failed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Urmărirea expedierilor: {Message}")]
    private static partial void Tracked(ILogger logger, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Urmărirea expedierilor: {Message}")]
    private static partial void CarrierUnavailable(ILogger logger, string message);
}
