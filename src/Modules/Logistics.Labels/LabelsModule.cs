using Logistics.Labels.Domain;
using Logistics.Labels.Infrastructure;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Labels;

/// <summary>
/// Foi colete: câte o foaie pe colet (din tiplă), cu transportul din plan și codul QR, plus
/// corecturile de mână. Logica: Domain/.
/// </summary>
public sealed class LabelsModule : Module
{
    public override string Id => "labels";

    public override string Title => "Foi colete";

    public override IReadOnlyList<string> Requires => ["planning"]; // transportul de pe foaie vine din plan

    public override void Register(IServiceCollection services)
    {
        services.AddSingleton<ILabelOverrideRepository, DbLabelOverrideRepository>();
        services.AddScoped<LabelCorrections>();
        services.AddScoped<LabelFactory>();
        services.AddScoped<ParcelLabels>();
        services.AddScoped<ParcelList>();
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Transport, "labels", "Foi colete", "tag", 40, key: "f"),
    ];
}
