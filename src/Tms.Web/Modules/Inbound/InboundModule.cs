using Tms.Inbound;
using Tms.Web.Modules.Inbound.Attention;
using Tms.Web.Modules.Inbound.Infrastructure;

namespace Tms.Web.Modules.Inbound;

/// <summary>
/// Sosiri: avizele furnizorilor, poarta, rampele, recepția și neconformitățile. Nucleul:
/// Tms.Inbound. La recepție anunță observatorii (<see cref="IReceiptObserver"/>) înscriși de
/// alte module (Depozitul: marfa bună intră în stoc).
/// </summary>
public sealed class InboundModule : Module
{
    public override string Id => "inbound";

    public override string Title => "Sosiri";

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<IArrivalRepository, DbArrivalRepository>();
        services.AddSingleton(InboundRules.Defaults);
        services.AddScoped<InboundService>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Inbound, "inbound", "Sosiri", """<path d="M2 7h12v10H2zM14 10h4l4 3v4h-8"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="18" r="2"/><path d="M8 3v5M5.5 5.5 8 8l2.5-2.5"/>""", 10, key: "o"),
        new(Area.Inbound, "inbound/docks", "Rampe", """<path d="M3 21V9l9-6 9 6v12"/><path d="M7 21v-8h10v8M7 17h10"/>""", 20, key: "m"),
        new(Area.Inbound, "inbound/issues", "Neconformități", """<path d="M5 3h10l4 4v14H5z"/><path d="M12 9v5M12 17v.5"/>""", 30, key: "n"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(ArrivalSearchSource)];

    public override IReadOnlyList<Type> Attention => [typeof(ArrivalAttention)];
}
