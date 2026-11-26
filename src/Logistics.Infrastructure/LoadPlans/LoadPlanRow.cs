using System.Text.Json;
using Logistics.Domain.LoadPlans;
using Logistics.Domain.Shared;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.LoadPlans;

/// <summary>
/// O simulare de încărcare (tabela load_plans): numele și cine a salvat-o, iar spațiul, marfa și
/// pozițiile într-un document json (text, ca <see cref="PlanDocument"/>). Fiecare salvare crește
/// <see cref="Version"/>; una peste o versiune veche e refuzată.
/// </summary>
internal sealed class LoadPlanRow
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public required string Document { get; set; }

    public DateTimeOffset SavedAt { get; set; }

    public required string SavedBy { get; set; }

    public int Version { get; set; }

    public static LoadPlanRow From(LoadPlan plan) => new()
    {
        Id = plan.Id ?? 0,
        Name = plan.Name,
        Document = JsonSerializer.Serialize(new PlanDocument(plan.Space, plan.Goods, plan.Placements), DocumentJson.Options),
        SavedAt = plan.SavedAt,
        SavedBy = plan.SavedBy,
        Version = plan.Version,
    };

    public LoadPlan ToPlan()
    {
        var document = DocumentJson.Read<PlanDocument>(Document);

        return new LoadPlan
        {
            Id = checked((int)Id),
            Name = Name,
            Space = document.Space,
            Goods = document.Goods,
            Placements = document.Placements,
            SavedAt = SavedAt,
            SavedBy = SavedBy,
            Version = Version,
        };
    }

    /// <summary>Ce stă în coloana document.</summary>
    private sealed record PlanDocument(CargoSpace Space, IReadOnlyList<LoadGoods> Goods, IReadOnlyList<Placement> Placements);

    internal sealed class Table : IEntityTypeConfiguration<LoadPlanRow>
    {
        public void Configure(EntityTypeBuilder<LoadPlanRow> plan)
        {
            plan.ToTable("load_plans");
            plan.Property(row => row.Name).HasMaxLength(LoadPlan.NameMaxLength);
            plan.Property(row => row.SavedBy).HasMaxLength(200);
            plan.Property(row => row.Version).IsConcurrencyToken();
            plan.HasIndex(row => row.SavedAt);
        }
    }
}
