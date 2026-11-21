using Logistics.Loading;
using Logistics.Web.Modules.Loading.Infrastructure;

namespace Logistics.Web.Modules.Loading;

/// <summary>
/// Încărcare: încărcăturile planului confirmat (cursele flotei, cu ultima oprire întâi, și
/// transportatorii); o încărcătură pleacă doar când tot e cules. Nucleul: Logistics.Loading.
/// </summary>
public sealed class LoadingModule : Module
{
    public override string Id => "loading";

    public override string Title => "Încărcare";

    public override IReadOnlyList<string> Requires => ["warehouse", "planning"]; // ce e cules și planul confirmat

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<ILoadRepository, DbLoadRepository>();
        services.AddScoped<LoadingService>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Warehouse, "warehouse/loading", "Încărcare", "truck-loading", 27, key: "b"),
    ];
}
