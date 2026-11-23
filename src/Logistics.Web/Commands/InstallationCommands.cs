using System.CommandLine;
using Logistics.Domain.Shipping;
using Logistics.Infrastructure.Data;

namespace Logistics.Web.Commands;

/// <summary>
/// Comenzile instalării, din terminal (System.CommandLine). Fiecare are <c>--help</c>.
/// <code>
/// dotnet Logistics.Web.dll migrate
/// dotnet Logistics.Web.dll shipments track
/// </code>
/// Fără o comandă din listă, pornește aplicația web.
/// </summary>
public static class InstallationCommands
{
    private static readonly string[] Names = ["migrate", "shipments", "--help", "-h", "-?", "--version"];

    /// <summary>Argumentele cer o comandă, nu aplicația web.</summary>
    public static bool Handles(IReadOnlyList<string> args) => args.Count > 0 && Names.Contains(args[0]);

    /// <summary>Rulează comanda din argumente; codul de ieșire (0 = a mers).</summary>
    public static Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> args, ITerminal terminal, CancellationToken cancellationToken = default)
    {
        var root = new RootCommand("Logistics: comenzile instalării.")
        {
            Migrate(services),
            Shipments(services, terminal),
        };

        return root.Parse(args).InvokeAsync(new InvocationConfiguration { Output = terminal.Output, Error = terminal.Error }, cancellationToken);
    }

    private static Command Migrate(IServiceProvider services)
    {
        var command = new Command(Names[0], "Aduce schema bazei la zi: aplică migrările care nu s-au aplicat încă.");
        command.SetAction(async (_, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<Migrator>().RunAsync(cancellationToken).ConfigureAwait(false);

            return 0;
        });

        return command;
    }

    private static Command Shipments(IServiceProvider services, ITerminal terminal)
    {
        var track = new Command("track", "Întreabă transportatorii unde au ajuns coletele cu AWB.");
        track.SetAction(async (_, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ShipmentTracker>().TrackAsync(cancellationToken).ConfigureAwait(false);
            await terminal.Output.WriteLineAsync(outcome.Message).ConfigureAwait(false);

            return 0;
        });

        return new Command(Names[1], "Expedierile.") { track };
    }
}
