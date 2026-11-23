using Logistics.Kernel;
using Logistics.Orders.Domain;
using Logistics.Planning.Attention;
using Logistics.Planning.Domain;
using Logistics.Planning.Domain.Dashboard;
using Logistics.Planning.Domain.Routing;
using Logistics.Planning.Infrastructure;
using Logistics.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Planning;

/// <summary>
/// Planificarea zilei: planul (propunere, mutări, confirmare), cursele flotei pe hartă, panoul
/// principal (cu aranjarea widgeturilor), rutarea și starea zilei din bara de status. Logica:
/// Domain/ (rutarea în Domain/Routing/).
/// </summary>
public sealed class PlanningModule : Module
{
    /// <summary>Clientul HTTP al serverului de rutare: 20 s pentru răspuns, 2 s pentru conectare.</summary>
    public const string OsrmClient = "osrm";

    /// <summary>Adresa serverului de rutare (OSRM); local e cel din docker-compose.</summary>
    public const string OsrmSetting = "Logistics:Routing:OsrmUrl";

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
        services.AddScoped<IOrderTransports, PlannedOrderTransports>(); // pagina Comenzi
        services.AddSingleton<DashboardLayoutValidator>();
        services.AddSingleton<IDashboardLayoutStore, DbDashboardLayoutStore>();
        services.AddScoped<DashboardLayouts>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "planning", "Planificare", "calendar-event", 20, key: "p"),
        new(Area.Transport, "trips", "Curse", "route", 30, key: "r"),
    ];

    public override IReadOnlyList<string> StatusBar => ["planning"];

    public override IReadOnlyList<Type> Attention => [typeof(PlanAttention)];

    public override string? Home => "~/Views/Planning/Dashboard.cshtml";
}
