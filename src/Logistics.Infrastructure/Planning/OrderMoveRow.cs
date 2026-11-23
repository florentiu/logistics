using Logistics.Domain.Planning;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Planning;

/// <summary>Mutarea unei comenzi de către dispecer (tabela order_moves): ținta ei, ca text (<see cref="MoveTarget"/>).</summary>
internal sealed class OrderMoveRow
{
    public required string OrderNumber { get; set; }

    public required string Target { get; set; }

    public DateTimeOffset MovedAt { get; set; }

    public static OrderMoveRow From(string orderNumber, MoveTarget target, DateTimeOffset at) =>
        new() { OrderNumber = orderNumber, Target = target.ToString(), MovedAt = at };

    /// <summary>Ținta din domeniu; null pentru una scrisă altfel decât o știe aplicația.</summary>
    public MoveTarget? ToTarget() => MoveTarget.Parse(Target);

    internal sealed class Table : IEntityTypeConfiguration<OrderMoveRow>
    {
        public void Configure(EntityTypeBuilder<OrderMoveRow> move)
        {
            move.ToTable("order_moves");
            move.HasKey(row => row.OrderNumber);
            move.Property(row => row.OrderNumber).HasMaxLength(20);
            move.Property(row => row.Target).HasMaxLength(20);
        }
    }
}
