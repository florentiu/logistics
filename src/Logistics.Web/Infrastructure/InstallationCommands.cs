using System.CommandLine;
using Logistics.Web.Modules;
using Logistics.Web.Modules.Shipping.Infrastructure;

namespace Logistics.Web.Infrastructure;

/// <summary>
/// Comenzile instalării, din terminal (System.CommandLine). Fiecare are <c>--help</c>.
/// <code>
/// dotnet Logistics.Web.dll migrate
/// dotnet Logistics.Web.dll modules --disable history --enable labels
/// dotnet Logistics.Web.dll shipments track
/// </code>
/// Fără o comandă din listă, pornește aplicația web.
/// </summary>
public static class InstallationCommands
{
    private static readonly string[] Names = ["migrate", "modules", "shipments", "--help", "-h", "-?", "--version"];

    /// <summary>Argumentele cer o comandă, nu aplicația web.</summary>
    public static bool Handles(IReadOnlyList<string> args) => args.Count > 0 && Names.Contains(args[0]);

    /// <summary>Rulează comanda din argumente; codul de ieșire (0 = a mers).</summary>
    public static Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> args, ITerminal terminal, CancellationToken cancellationToken = default)
    {
        var root = new RootCommand("Logistics: comenzile instalării.")
        {
            Migrate(services),
            Modules(services, terminal),
            Shipments(services, terminal),
        };

        return root.Parse(args).InvokeAsync(new InvocationConfiguration { Output = terminal.Output, Error = terminal.Error }, cancellationToken);
    }

    private static Command Migrate(IServiceProvider services)
    {
        var command = new Command(Names[0], "Aduce schema bazei la zi: rulează scripturile care n-au rulat încă.");
        command.SetAction(_ =>
        {
            services.GetRequiredService<Migrator>().Run();

            return 0;
        });

        return command;
    }

    private static Command Modules(IServiceProvider services, ITerminal terminal)
    {
        var enable = new Option<string[]>("--enable") { Description = "Pornește modulul (și ce îi trebuie). Se poate da de mai multe ori.", DefaultValueFactory = _ => [] };
        var disable = new Option<string[]>("--disable") { Description = "Oprește modulul. Se poate da de mai multe ori.", DefaultValueFactory = _ => [] };
        var all = new Option<bool>("--all") { Description = "Pornește toate modulele." };

        var command = new Command(Names[1], "Modulele firmei: le arată, le pornește sau le oprește.") { enable, disable, all };
        command.SetAction(async (result, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<CompanyModulesCommand>()
                .RunAsync(result.GetRequiredValue(enable), result.GetRequiredValue(disable), result.GetValue(all), terminal, cancellationToken)
                .ConfigureAwait(false);
        });

        return command;
    }

    private static Command Shipments(IServiceProvider services, ITerminal terminal)
    {
        var track = new Command("track", "Întreabă transportatorii unde au ajuns coletele cu AWB (dacă modulul Expedieri e pornit).");
        track.SetAction(async (_, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ShipmentTracker>().TrackAsync(cancellationToken).ConfigureAwait(false);
            await terminal.Output.WriteLineAsync(outcome.Message).ConfigureAwait(false);

            return 0;
        });

        return new Command(Names[2], "Expedierile.") { track };
    }
}
