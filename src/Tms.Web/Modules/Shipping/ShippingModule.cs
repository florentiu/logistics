using System.Globalization;
using Tms.Planning;
using Tms.Shared;
using Tms.Shipping;
using Tms.Shipping.Gateway;
using Tms.Shipping.Innoship;
using Tms.Transport;
using Tms.Web.Modules.Shipping.Attention;
using Tms.Web.Modules.Shipping.Infrastructure;

namespace Tms.Web.Modules.Shipping;

/// <summary>
/// Expedieri: la confirmarea planului, o expediere pentru fiecare comandă trimisă printr-un
/// transportator; AWB-ul (de mână sau din integrare), eticheta PDF, stările (de mână, din
/// urmărire și din webhook). Nucleul: Tms.Shipping.
/// </summary>
public sealed class ShippingModule : Module
{
    /// <summary>Adresele Innoship (implicit cele de producție), ca <c>services.innoship</c> din Laravel.</summary>
    public const string InnoshipApiSetting = "Tms:Innoship:ApiUrl";

    public const string InnoshipQuerySetting = "Tms:Innoship:QueryUrl";

    public override string Id => "shipping";

    public override string Title => "Expedieri";

    public override IReadOnlyList<string> Requires => ["planning"];

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IShipmentRepository, DbShipmentRepository>();
        services.AddScoped<ShippingService>();
        services.AddScoped<IPlanObserver, ShipmentsOnConfirm>(); // la confirmarea planului: expedierile
        services.AddSingleton<ShipmentSearch>();
        services.AddScoped<TrackShipmentsCommand>();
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
                // ca în PHP: un text gol înseamnă „fără”, iar un număr scris greșit e 0
                string Option(string key) => carrier.Options.TryGetValue(key, out var option) ? option.ToString() : "";
                int Number(string key, int fallback) => Option(key) is { Length: > 0 } text
                    ? int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0
                    : fallback;

                return new InnoshipGateway(provider.GetRequiredService<IHttpTransport>(), new InnoshipConfig(
                    ApiKey: apiKey,
                    Location: Option("location"),
                    CourierId: Option("courierId").Length > 0 ? Number("courierId", 0) : null,
                    ServiceId: Math.Max(1, Number("serviceId", 1)),
                    ApiUrl: configuration[InnoshipApiSetting] is { Length: > 0 } api ? new Uri(api) : null,
                    QueryUrl: configuration[InnoshipQuerySetting] is { Length: > 0 } query ? new Uri(query) : null));
            },
        }));
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "shipments", "Expedieri", """<path d="M3 7l9-4 9 4v10l-9 4-9-4z"/><path d="M3 7l9 4 9-4M12 11v10"/>""", 35, key: "e"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(ShipmentSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(ShipmentAttention)];
}
