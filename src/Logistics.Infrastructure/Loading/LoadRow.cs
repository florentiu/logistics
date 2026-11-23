using Logistics.Domain.Loading;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Loading;

/// <summary>O încărcătură încărcată (tabela loads): o singură dată pe zi și cheie.</summary>
internal sealed class LoadRow
{
    public long Id { get; set; }

    public DateOnly PlanDate { get; set; }

    public required string LoadKey { get; set; }

    public required string Title { get; set; }

    public int Orders { get; set; }

    public int Parcels { get; set; }

    public DateTimeOffset LoadedAt { get; set; }

    public required string UserName { get; set; }

    public static LoadRow From(Loaded loaded) => new()
    {
        PlanDate = loaded.PlanDate,
        LoadKey = loaded.Key,
        Title = loaded.Title,
        Orders = loaded.Orders,
        Parcels = loaded.Parcels,
        LoadedAt = loaded.At,
        UserName = loaded.By,
    };

    public Loaded ToLoaded() => new(PlanDate, LoadKey, Title, Orders, Parcels, LoadedAt, UserName);

    internal sealed class Table : IEntityTypeConfiguration<LoadRow>
    {
        public void Configure(EntityTypeBuilder<LoadRow> load)
        {
            load.ToTable("loads");
            load.Property(row => row.LoadKey).HasMaxLength(40);
            load.Property(row => row.Title).HasMaxLength(120);
            load.HasIndex(row => new { row.PlanDate, row.LoadKey }).IsUnique();
        }
    }
}
