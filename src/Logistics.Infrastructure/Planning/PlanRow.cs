using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Planning;

/// <summary>Un plan confirmat (tabela plans): ziua lui și când a fost confirmat; rândurile lui pleacă odată cu el.</summary>
internal sealed class PlanRow
{
    public DateOnly PlanDate { get; set; }

    public DateTimeOffset ConfirmedAt { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<PlanRow>
    {
        public void Configure(EntityTypeBuilder<PlanRow> plan)
        {
            plan.ToTable("plans");
            plan.HasKey(row => row.PlanDate);
        }
    }
}
