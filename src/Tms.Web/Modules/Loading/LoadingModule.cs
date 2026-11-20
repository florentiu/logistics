using Tms.Loading;
using Tms.Web.Modules.Loading.Infrastructure;

namespace Tms.Web.Modules.Loading;

/// <summary>
/// Încărcare: încărcăturile planului confirmat (cursele flotei, cu ultima oprire întâi, și
/// transportatorii); o încărcătură pleacă doar când tot e cules. Nucleul: Tms.Loading.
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
        new(Area.Warehouse, "warehouse/loading", "Încărcare", """<path d="M9 6h9v11H9zM18 10h3v7h-3"/><circle cx="12" cy="19" r="1.5"/><circle cx="19.5" cy="19" r="1.5"/><path d="M2 11.5h5M5 9l2 2.5L5 14"/>""", 27, key: "b"),
    ];
}
