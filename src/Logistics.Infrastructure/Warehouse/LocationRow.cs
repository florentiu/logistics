using Logistics.Domain.Warehouse;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Warehouse;

/// <summary>O locație din depozit (tabela locations): raftul, coloana și nivelul, și de ce e blocată.</summary>
internal sealed class LocationRow
{
    public required string Code { get; set; }

    public string RackRow { get; set; } = "";

    public short RackColumn { get; set; }

    public short RackLevel { get; set; }

    public string? BlockedReason { get; set; }

    public static LocationRow From(Location location) => new()
    {
        Code = location.Code,
        RackRow = location.Row,
        RackColumn = checked((short)location.Column),
        RackLevel = checked((short)location.Level),
        BlockedReason = location.BlockedReason,
    };

    public Location ToLocation() => new(Code, RackRow, RackColumn, RackLevel, BlockedReason);

    internal sealed class Table : IEntityTypeConfiguration<LocationRow>
    {
        public void Configure(EntityTypeBuilder<LocationRow> location)
        {
            location.ToTable("locations");
            location.HasKey(row => row.Code);
            location.Property(row => row.Code).HasMaxLength(20);
            location.Property(row => row.RackRow).HasMaxLength(4);
            location.Property(row => row.BlockedReason).HasMaxLength(Location.ReasonMaxLength);
        }
    }
}
