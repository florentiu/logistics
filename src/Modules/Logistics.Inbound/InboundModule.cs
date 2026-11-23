using Logistics.Inbound.Attention;
using Logistics.Inbound.Domain;
using Logistics.Inbound.Infrastructure;
using Logistics.Inbound.Search;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Inbound;

/// <summary>
/// Sosiri: avizele furnizorilor, poarta, rampele, recepția și neconformitățile. Logica:
/// Domain/. La recepție anunță observatorii (<see cref="IReceiptObserver"/>) înscriși de
/// alte module (Depozitul: marfa bună intră în stoc).
/// </summary>
public sealed class InboundModule : Module
{
    public override string Id => "inbound";

    public override string Title => "Sosiri";

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IArrivalRepository, DbArrivalRepository>();
        services.AddSingleton<IArrivalSearch, ArrivalSearch>();
        services.AddSingleton(InboundRules.Defaults);
        services.AddScoped<InboundService>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Inbound, "inbound", "Sosiri", "truck-delivery", 10, key: "o"),
        new(Area.Inbound, "inbound/docks", "Rampe", "door", 20, key: "m"),
        new(Area.Inbound, "inbound/issues", "Neconformități", "file-alert", 30, key: "n"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(ArrivalSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(ArrivalAttention)];
}
