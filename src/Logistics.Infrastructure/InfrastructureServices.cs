using Logistics.Domain.Fleet;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Labels;
using Logistics.Domain.Loading;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;
using Logistics.Domain.Planning.Dashboard;
using Logistics.Domain.Planning.Routing;
using Logistics.Domain.Settings;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Shared;
using Logistics.Domain.Shipping;
using Logistics.Domain.Shipping.Gateway;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Accounts;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Fleet;
using Logistics.Infrastructure.History;
using Logistics.Infrastructure.Http;
using Logistics.Infrastructure.Inbound;
using Logistics.Infrastructure.Innoship;
using Logistics.Infrastructure.Keys;
using Logistics.Infrastructure.Labels;
using Logistics.Infrastructure.Loading;
using Logistics.Infrastructure.Orders;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Routing;
using Logistics.Infrastructure.Settings;
using Logistics.Infrastructure.Shipping;
using Logistics.Infrastructure.Warehouse;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Logistics.Infrastructure;

public static class InfrastructureServices
{
    /// <summary>Numele șirului de conexiune: <c>ConnectionStrings:Logistics</c> (sau <c>ConnectionStrings__Logistics</c>).</summary>
    public const string ConnectionName = "Logistics";

    /// <summary>Adresa serverului de rutare (OSRM); local e cel din docker-compose.</summary>
    public const string OsrmSetting = "Logistics:Routing:OsrmUrl";

    /// <summary>Adresele API-ului Innoship, dacă nu sunt cele implicite (de exemplu mediul de test al lor).</summary>
    public const string InnoshipApiSetting = "Logistics:Innoship:ApiUrl";

    public const string InnoshipQuerySetting = "Logistics:Innoship:QueryUrl";

    /// <summary>Clientul HTTP al serverului de rutare: 20 s pentru răspuns, 2 s pentru conectare.</summary>
    private const string OsrmClient = "osrm";

    /// <summary>Clientul HTTP al integrărilor (transportatori, ERP): 30 s pentru răspuns, 5 s pentru conectare.</summary>
    private const string IntegrationsClient = "integrations";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Ce folosește logica din afară: baza de date (un singur șir de conexiune: o instalare are
        /// o singură bază), unitatea de lucru, migrările, repository-urile și interogările,
        /// integrările (transportatorii, serverul de rutare), cheile și urmărirea expedierilor.
        /// Pentru o comandă din terminal (<paramref name="command"/>): fără conturi.
        /// </summary>
        public IServiceCollection AddInfrastructure(IConfiguration configuration, IHostEnvironment environment, bool command = false)
        {
            services.AddSingleton(provider => NpgsqlDataSource.Create(ConnectionString(provider)));
            services.AddSingleton<Database>();
            services.AddSingleton<IUnitOfWork>(provider => provider.GetRequiredService<Database>());
            services.AddSingleton(provider => new Migrator(ConnectionString(provider), provider.GetRequiredService<ILogger<Migrator>>()));
            if (!command)
            {
                services.AddDbContext<AccountsDbContext>((provider, options) => options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));
                services.AddScoped(provider => new UserAccounts(provider.GetRequiredService<AccountsDbContext>(), provider.GetRequiredService<TimeProvider>()));
            }
            services.AddKeys(configuration, environment, command);

            services.AddSingleton<ISettingsRepository, DbSettingsRepository>();
            services.AddSingleton<IFleetRepository, DbFleetRepository>();
            // istoricul se scrie din toate funcțiile; pagina Istoric îl citește pe pagini
            services.AddSingleton<DbHistoryRepository>();
            services.AddSingleton<IHistoryRepository>(provider => provider.GetRequiredService<DbHistoryRepository>());
            services.AddSingleton<IHistorySearch>(provider => provider.GetRequiredService<DbHistoryRepository>());
            services.AddSingleton<IArrivalRepository, DbArrivalRepository>();
            services.AddSingleton<IArrivalSearch, ArrivalSearch>();
            services.AddSingleton<IWarehouseRepository, DbWarehouseRepository>();
            services.AddSingleton<IPickRepository, DbPickRepository>();
            services.AddSingleton<IOrderRepository, DbOrderRepository>();
            services.AddSingleton<IOrderSearch, OrderSearch>();
            services.AddSingleton<IPlanRepository, DbPlanRepository>();
            services.AddSingleton<IDashboardLayoutStore, DbDashboardLayoutStore>();
            services.AddSingleton<ILabelOverrideRepository, DbLabelOverrideRepository>();
            services.AddSingleton<IShipmentRepository, DbShipmentRepository>();
            services.AddSingleton<IShipmentSearch, ShipmentSearch>();
            services.AddSingleton<IShipmentAlerts, ShipmentAlerts>();
            services.AddSingleton<ILoadRepository, DbLoadRepository>();

            services.AddRouting();
            services.AddCarriers();
            services.AddHostedService<ShipmentTracking>(); // pornește doar cu aplicația, nu la o comandă

            return services;
        }

        /// <summary>Distanțele și drumurile: serverul de rutare (OSRM), cu cache în bază.</summary>
        private void AddRouting()
        {
            services.AddSingleton<IRoadCache, DbRoadCache>();
            services.AddHttpClient(OsrmClient, client => client.Timeout = TimeSpan.FromSeconds(20))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2) });
            services.AddTransient<IRoadNetwork>(provider => new OsrmRoads(
                new Uri(provider.GetRequiredService<IConfiguration>()[OsrmSetting] ?? "http://localhost:5050"),
                new HttpClientTransport(provider.GetRequiredService<IHttpClientFactory>().CreateClient(OsrmClient)),
                provider.GetRequiredService<IRoadCache>(),
                provider.GetRequiredService<TimeProvider>()));
        }

        /// <summary>Integrările transportatorilor: cheia din Setări („innoship”) → adaptorul; o integrare nouă = încă o intrare.</summary>
        private void AddCarriers()
        {
            services.AddHttpClient(IntegrationsClient, client => client.Timeout = TimeSpan.FromSeconds(30))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) });
            services.AddTransient<IHttpTransport>(provider =>
                new HttpClientTransport(provider.GetRequiredService<IHttpClientFactory>().CreateClient(IntegrationsClient)));
            services.AddScoped(provider => new Gateways(new Dictionary<string, Func<Carrier, CancellationToken, ValueTask<ICarrierGateway>>>
            {
                ["innoship"] = async (carrier, cancellationToken) =>
                {
                    var secrets = provider.GetRequiredService<ISecrets>();
                    var configuration = provider.GetRequiredService<IConfiguration>();
                    var apiKey = await secrets.GetAsync(carrier.SecretKey, cancellationToken).ConfigureAwait(false)
                        ?? throw new GatewayException($"{carrier.Name}: lipsește cheia API Innoship (Setări → Transportatori).");
                    var options = carrier.Innoship ?? throw new GatewayException($"{carrier.Name}: lipsește locația din contul Innoship (Setări → Transportatori).");

                    return new InnoshipGateway(provider.GetRequiredService<IHttpTransport>(), new InnoshipConfig(
                        ApiKey: apiKey,
                        Location: options.Location,
                        CourierId: options.CourierId,
                        ServiceId: options.ServiceId,
                        ApiUrl: configuration[InnoshipApiSetting] is { Length: > 0 } api ? new Uri(api) : null,
                        QueryUrl: configuration[InnoshipQuerySetting] is { Length: > 0 } query ? new Uri(query) : null));
                },
            }));
        }
    }

    // citit abia când e nevoie de bază, ca testele să-l poată schimba
    private static string ConnectionString(IServiceProvider provider) =>
        provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionName)
        ?? throw new InvalidOperationException($"Lipsește șirul de conexiune la baza de date (ConnectionStrings:{ConnectionName}).");
}
