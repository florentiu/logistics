using Tms.Labels;
using Tms.Web.Modules.Labels.Infrastructure;

namespace Tms.Web.Modules.Labels;

/// <summary>
/// Foi colete: câte o foaie pe colet (din tiplă), cu transportul din plan și codul QR, plus
/// corecturile de mână. Nucleul: Tms.Labels.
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
        new(Area.Transport, "labels", "Foi colete", """<path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/>""", 40, key: "f"),
    ];
}
