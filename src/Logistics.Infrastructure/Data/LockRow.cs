using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// O blocare cu nume (tabela locks): o tranzacție care schimbă rândul îl ține până la commit sau la
/// anulare, iar alta care vrea același nume stă la rând (<see cref="LogisticsDbContext.HoldAsync"/>). Merge
/// la fel pe orice server. <see cref="Holds"/> doar numără de câte ori a fost ținut.
/// </summary>
internal sealed class LockRow
{
    public required string Name { get; set; }

    public long Holds { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<LockRow>
    {
        public void Configure(EntityTypeBuilder<LockRow> hold)
        {
            hold.ToTable("locks");
            hold.HasKey(row => row.Name);
            hold.Property(row => row.Name).HasMaxLength(100);
        }
    }
}
