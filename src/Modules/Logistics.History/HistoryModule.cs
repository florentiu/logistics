using Logistics.History.Domain;
using Logistics.History.Infrastructure;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.History;

/// <summary>Istoricul: cine a făcut ce și când (planul, foile, expedierile, sosirile). Logica: Domain/.</summary>
public sealed class HistoryModule : Module
{
    public override string Id => "history";

    public override string Title => "Istoric";

    // se scrie oricare ar fi modulele pornite; oprit, doar nu se vede pagina
    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<DbHistoryRepository>();
        services.AddSingleton<IHistoryRepository>(services => services.GetRequiredService<DbHistoryRepository>());
        services.AddSingleton<IHistorySearch>(services => services.GetRequiredService<DbHistoryRepository>());
        services.AddScoped<HistoryLog>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "history", "Istoric", "history", 50, key: "i"),
    ];
}
