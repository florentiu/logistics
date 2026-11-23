using Logistics.Kernel;
using Logistics.Planning.Domain;
using Logistics.Platform.Modules;
using Logistics.Settings.Domain.Transport;
using Logistics.Shipping.Attention;
using Logistics.Shipping.Domain;
using Logistics.Shipping.Domain.Gateway;
using Logistics.Shipping.Domain.Innoship;
using Logistics.Shipping.Infrastructure;
using Logistics.Shipping.Search;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Shipping;

/// <summary>
/// Expedieri: la confirmarea planului, o expediere pentru fiecare comandă trimisă printr-un
/// transportator; AWB-ul (de mână sau din integrare), eticheta PDF, stările (de mână, din
/// urmărire și din webhook). Logica: Domain/.
/// </summary>
public sealed class ShippingModule : Module
{
    /// <summary>Adresele Innoship (implicit cele de producție), din configurare.</summary>
    public const string InnoshipApiSetting = "Logistics:Innoship:ApiUrl";

    public const string InnoshipQuerySetting = "Logistics:Innoship:QueryUrl";

    public override string Id => "shipping";

    public override string Title => "Expedieri";

    public override IReadOnlyList<string> Requires => ["planning"];

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IShipmentRepository, DbShipmentRepository>();
        services.AddScoped<ShippingService>();
        services.AddScoped<IPlanObserver, ShipmentsOnConfirm>(); // la confirmarea planului: expedierile
        services.AddSingleton<IShipmentSearch, ShipmentSearch>();
        services.AddScoped<ShipmentTracker>();
        services.AddHostedService<ShipmentTracking>();

        // integrările transportatorilor: cheia din Setări („innoship”) → adaptorul; o integrare nouă = încă o intrare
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

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "shipments", "Expedieri", "package", 35, key: "e"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(ShipmentSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(ShipmentAttention)];
}
