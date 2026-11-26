using Logistics.Domain.Containers;

namespace Logistics.Infrastructure.Containers;

/// <summary>
/// Urmărirea periodică a containerelor, în aplicație: la fiecare oră de la pornire, o rulare după
/// alta (niciodată două deodată), întreabă sursele de containerele care au nevoie
/// (<see cref="ContainerService.TrackDueAsync"/>). Intervalul se schimbă din
/// <c>Logistics:Containers:TrackEveryMinutes</c>; 0 o oprește (de exemplu pe a doua instanță).
/// </summary>
internal sealed partial class ContainerTracking(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<ContainerTracking> logger) : BackgroundService
{
    public const string Setting = "Logistics:Containers:TrackEveryMinutes";

    private PeriodicTimer? schedule;

    /// <summary>Programul pornește odată cu aplicația: primul interval se numără de la pornire.</summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var minutes = configuration.GetValue(Setting, 60);
        if (minutes > 0)
        {
            schedule = new PeriodicTimer(TimeSpan.FromMinutes(minutes), clock);
        }

        return base.StartAsync(cancellationToken);
    }

    public override void Dispose()
    {
        schedule?.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (schedule is null)
        {
            return;
        }

        while (await schedule.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await TrackAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task TrackAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var asked = await scope.ServiceProvider.GetRequiredService<ContainerService>().TrackDueAsync(stoppingToken).ConfigureAwait(false);
            Tracked(logger, asked);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Failed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Urmărirea containerelor nu a mers; se încearcă din nou la următoarea rulare.")]
    private static partial void Failed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Urmărirea containerelor: {Count} containere întrebate")]
    private static partial void Tracked(ILogger logger, int count);
}
