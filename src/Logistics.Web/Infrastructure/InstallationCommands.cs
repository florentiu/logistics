using System.CommandLine;
using Logistics.Web.Accounts;
using Logistics.Web.Modules;
using Logistics.Web.Modules.Shipping.Infrastructure;

namespace Logistics.Web.Infrastructure;

/// <summary>
/// Comenzile instalării, din terminal (System.CommandLine). Fiecare are <c>--help</c>.
/// <code>
/// dotnet Logistics.Web.dll migrate
/// dotnet Logistics.Web.dll users create ana@firma.ro --name "Ana Pop" --role admin
/// dotnet Logistics.Web.dll users unlink ana@firma.ro
/// dotnet Logistics.Web.dll modules --disable history --enable labels
/// dotnet Logistics.Web.dll shipments track
/// </code>
/// Fără o comandă din listă, pornește aplicația web.
/// </summary>
public static class InstallationCommands
{
    private static readonly string[] Names = ["migrate", "users", "modules", "shipments", "--help", "-h", "-?", "--version"];

    /// <summary>Argumentele cer o comandă, nu aplicația web.</summary>
    public static bool Handles(IReadOnlyList<string> args) => args.Count > 0 && Names.Contains(args[0]);

    /// <summary>Rulează comanda din argumente; codul de ieșire (0 = a mers).</summary>
    public static Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> args, ITerminal terminal, CancellationToken cancellationToken = default)
    {
        var root = new RootCommand("Logistics: comenzile instalării.")
        {
            Migrate(services),
            Users(services, terminal),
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

    private static Command Users(IServiceProvider services, ITerminal terminal)
    {
        var email = new Argument<string>("email") { Description = "Emailul: cu el intră în cont." };
        var name = new Option<string?>("--name") { Description = "Numele, cum apare în aplicație (implicit, partea dinaintea @)." };
        name.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<string?>() is { } value && (value.Trim().Length == 0 || value.Length > CreateUserCommand.MaximumNameLength))
            {
                result.AddError($"Numele trebuie să aibă între 1 și {CreateUserCommand.MaximumNameLength} de caractere.");
            }
        });
        var role = new Option<string>("--role") { Description = "Rolul contului.", DefaultValueFactory = _ => User.Dispatcher };
        role.AcceptOnlyFromAmong([.. User.Roles.Keys]);

        var create = new Command("create", "Un cont nou. Parola se cere în terminal (nu se vede și nu rămâne în istoricul comenzilor).") { email, name, role };
        create.SetAction(async (result, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<CreateUserCommand>()
                .RunAsync(result.GetRequiredValue(email), result.GetValue(name), result.GetRequiredValue(role), terminal)
                .ConfigureAwait(false);
        });

        var linked = new Argument<string>("email") { Description = "Emailul contului." };
        var unlink = new Command("unlink", "Contul nu mai e legat de omul de la furnizorul de identitate al firmei (refăcut acolo): la următoarea intrare se leagă din nou, după email.") { linked };
        unlink.SetAction(async (result, cancellationToken) =>
        {
            await using var scope = services.CreateAsyncScope();

            return await scope.ServiceProvider.GetRequiredService<UnlinkUserCommand>()
                .RunAsync(result.GetRequiredValue(linked), terminal)
                .ConfigureAwait(false);
        });

        return new Command(Names[1], "Conturile utilizatorilor.") { create, unlink };
    }

    private static Command Modules(IServiceProvider services, ITerminal terminal)
    {
        var enable = new Option<string[]>("--enable") { Description = "Pornește modulul (și ce îi trebuie). Se poate da de mai multe ori.", DefaultValueFactory = _ => [] };
        var disable = new Option<string[]>("--disable") { Description = "Oprește modulul. Se poate da de mai multe ori.", DefaultValueFactory = _ => [] };
        var all = new Option<bool>("--all") { Description = "Pornește toate modulele." };

        var command = new Command(Names[2], "Modulele firmei: le arată, le pornește sau le oprește.") { enable, disable, all };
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

        return new Command(Names[3], "Expedierile.") { track };
    }
}
