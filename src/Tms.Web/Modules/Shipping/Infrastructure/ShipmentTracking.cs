using Tms.Web.Accounts;

namespace Tms.Web.Modules.Shipping.Infrastructure;

/// <summary>
/// Urmărirea periodică a expedierilor, în aplicație: la fiecare 15 minute (în Laravel:
/// <c>Schedule::command('tms:urmarire')->everyFifteenMinutes()->withoutOverlapping()</c>).
/// Intervalul se schimbă din <c>Tms:Shipping:TrackEveryMinutes</c>; 0 o oprește (de exemplu
/// pe o a doua instanță a aplicației).
/// </summary>
public sealed partial class ShipmentTracking(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<ShipmentTracking> logger) : BackgroundService
{
    public const string Setting = "Tms:Shipping:TrackEveryMinutes";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = configuration.GetValue(Setting, 15);
        if (minutes <= 0)
        {
            return;
        }

        // o rulare după alta, niciodată două deodată (withoutOverlapping)
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<TrackShipmentsCommand>().RunAsync(new LoggedTerminal(logger), stoppingToken).ConfigureAwait(false);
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
    private static partial void Done(ILogger logger, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Urmărirea expedierilor: {Message}")]
    private static partial void Warned(ILogger logger, string message);

    // ce ar scrie comanda în consolă, în jurnalul aplicației
    private sealed class LoggedTerminal(ILogger logger) : ITerminal
    {
        public string Secret(string question) => throw new InvalidOperationException("Urmărirea nu cere nimic.");

        public void Info(string message) => Done(logger, message);

        public void Error(string message) => Warned(logger, message);
    }
}
