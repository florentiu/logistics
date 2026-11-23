using Logistics.Domain.Planning;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Planning;

/// <summary>
/// O comandă dintr-un plan confirmat (tabela plan_items): pe ce drum pleacă (<see cref="Method"/>:
/// flota, neplanificat sau transportatorul), cu ce mașină și la a câta oprire, și de ce.
/// <see cref="Position"/> e locul ei în plan.
/// </summary>
internal sealed class PlanItemRow
{
    public long Id { get; set; }

    public DateOnly PlanDate { get; set; }

    public int Position { get; set; }

    public required string OrderNumber { get; set; }

    public required string Method { get; set; }

    public string? VehicleId { get; set; }

    public int? Stop { get; set; }

    public required string Reason { get; set; }

    /// <summary>Comanda de pe locul <paramref name="position"/> (de la 1) din planul zilei.</summary>
    public static PlanItemRow From(DateOnly planDate, int position, PlannedOrder order) => new()
    {
        PlanDate = planDate,
        Position = position,
        OrderNumber = order.Order.Number,
        Method = order.Lane,
        VehicleId = order.VehicleId,
        Stop = order.Stop,
        Reason = order.Reason,
    };

    public PlanItem ToItem() => new(OrderNumber, Method, VehicleId, Stop, Reason);

    public ConfirmedLane ToLane() => new(Method, Reason);

    internal sealed class Table : IEntityTypeConfiguration<PlanItemRow>
    {
        public void Configure(EntityTypeBuilder<PlanItemRow> item)
        {
            item.ToTable("plan_items");
            item.Property(row => row.OrderNumber).HasMaxLength(20);
            item.Property(row => row.Method).HasMaxLength(20);
            item.Property(row => row.VehicleId).HasMaxLength(10);
            item.Property(row => row.Reason).HasMaxLength(200);
            item.HasOne<PlanRow>().WithMany().HasForeignKey(row => row.PlanDate).OnDelete(DeleteBehavior.Cascade);
            item.HasIndex(row => row.OrderNumber);
            item.HasIndex(row => row.Method);
        }
    }
}
