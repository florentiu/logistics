using Tms.Planning;
using Tms.Routing;
using Tms.Shared;
using Tms.Web.Modules.Planning.Attention;
using Tms.Web.Modules.Planning.Infrastructure;

namespace Tms.Web.Modules.Planning;

/// <summary>
/// Planificarea zilei: planul (propunere, mutări, confirmare), cursele flotei pe hartă, panoul
/// principal, rutarea și starea zilei din bara de status. Nucleul: Tms.Planning și Tms.Routing.
/// </summary>
public sealed class PlanningModule : Module
{
    /// <summary>Clientul HTTP al serverului de rutare: 20 s pentru răspuns, 2 s pentru conectare (ca în Laravel).</summary>
    public const string OsrmClient = "osrm";

    /// <summary>Adresa serverului de rutare (OSRM); local e cel din docker-compose.</summary>
    public const string OsrmSetting = "Tms:Routing:OsrmUrl";

    public override string Id => "planning";

    public override string Title => "Planificare";

    public override IReadOnlyList<string> Requires => ["orders"];

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IPlanRepository, DbPlanRepository>();
        services.AddSingleton<IRoadCache, DbRoadCache>();
        services.AddHttpClient(OsrmClient, client => client.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2) });
        services.AddTransient<IRoadNetwork>(provider => new OsrmRoads(
            new Uri(provider.GetRequiredService<IConfiguration>()[OsrmSetting] ?? "http://localhost:5050"),
            new HttpClientTransport(provider.GetRequiredService<IHttpClientFactory>().CreateClient(OsrmClient)),
            provider.GetRequiredService<IRoadCache>(),
            provider.GetRequiredService<TimeProvider>()));
        // planul se calculează o dată pe cerere; cine află de confirmare: IPlanObserver, din module
        services.AddScoped<PlanService>();
        services.AddScoped<TransportLookup>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "planning", "Planificare", """<rect x="3" y="5" width="18" height="16"/><path d="M3 10h18M8 3v4M16 3v4"/>""", 20, key: "p"),
        new(Area.Transport, "trips", "Curse", """<circle cx="6" cy="19" r="2.5"/><circle cx="18" cy="5" r="2.5"/><path d="M8.5 19H17a3.5 3.5 0 0 0 0-7H7a3.5 3.5 0 0 1 0-7h8.5"/>""", 30, key: "r"),
    ];

    public override IReadOnlyList<string> StatusBar => ["planning"];

    public override IReadOnlyList<Type> Attention => [typeof(PlanAttention)];

    public override string? Home => "~/Modules/Planning/Views/Dashboard.cshtml";
}
