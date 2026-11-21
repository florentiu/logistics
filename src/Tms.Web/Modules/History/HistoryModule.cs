using Tms.History;
using Tms.Web.Modules.History.Infrastructure;

namespace Tms.Web.Modules.History;

/// <summary>Istoricul: cine a făcut ce și când (planul, foile, expedierile, sosirile). Nucleul: Tms.History.</summary>
public sealed class HistoryModule : Module
{
    public override string Id => "history";

    public override string Title => "Istoric";

    // se scrie oricare ar fi modulele pornite; oprit, doar nu se vede pagina
    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<DbHistoryRepository>();
        services.AddSingleton<IHistoryRepository>(services => services.GetRequiredService<DbHistoryRepository>());
        services.AddScoped<HistoryLog>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "history", "Istoric", "history", 50, key: "i"),
    ];
}
