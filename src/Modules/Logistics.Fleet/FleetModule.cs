using Logistics.Fleet.Domain;
using Logistics.Fleet.Infrastructure;
using Logistics.Fleet.Search;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Fleet;

/// <summary>Flota: mașinile și încărcarea lor din cursele planului. Logica: Domain/.</summary>
public sealed class FleetModule : Module
{
    public override string Id => "fleet";

    public override string Title => "Flotă";

    public override IReadOnlyList<string> Requires => ["planning"]; // încărcarea vine din cursele planului

    public override void Register(IServiceCollection services) =>
        services.AddSingleton<IFleetRepository, DbFleetRepository>();

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "vehicles", "Vehicule", "truck", 45, key: "v"),
    ];

    public override IReadOnlyList<Type> Search => [typeof(VehicleSearchSource)];
}
