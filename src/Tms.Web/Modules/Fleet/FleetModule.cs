using Tms.Fleet;
using Tms.Web.Modules.Fleet.Infrastructure;

namespace Tms.Web.Modules.Fleet;

/// <summary>Flota: mașinile și încărcarea lor din cursele planului. Nucleul: Tms.Fleet.</summary>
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
