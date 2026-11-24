using Logistics.Domain.Inbound;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Inbound;

/// <summary>O sosire (tabela arrivals), cu produsele ei (<see cref="Lines"/>, tabela arrival_lines).</summary>
internal sealed class ArrivalRow
{
    public long Id { get; set; }

    public required string Number { get; set; }

    public required string Supplier { get; set; }

    public string? SupplierCui { get; set; }

    public DateTimeOffset ExpectedAt { get; set; }

    public short SlotMinutes { get; set; }

    public short? Dock { get; set; }

    public string? Plate { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset AnnouncedAt { get; set; }

    public DateTimeOffset? ArrivedAt { get; set; }

    public DateTimeOffset? DockedAt { get; set; }

    public DateTimeOffset? ReceivedAt { get; set; }

    public DateTimeOffset? DepartedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public string Resolution { get; set; } = "";

    public List<ArrivalLineRow> Lines { get; set; } = [];

    /// <summary>Rândul sosirii, cu produsele în ordinea lor; id-ul e al sosirii (0 pentru una nouă).</summary>
    public static ArrivalRow From(Arrival arrival) => new()
    {
        Id = arrival.Id ?? 0,
        Number = arrival.Number,
        Supplier = arrival.Supplier,
        SupplierCui = arrival.SupplierCui,
        ExpectedAt = arrival.ExpectedAt,
        SlotMinutes = checked((short)arrival.SlotMinutes),
        Dock = arrival.Dock is { } dock ? checked((short)dock) : null,
        Plate = arrival.Plate,
        Status = arrival.Status.Value,
        AnnouncedAt = arrival.AnnouncedAt,
        ArrivedAt = arrival.ArrivedAt,
        DockedAt = arrival.DockedAt,
        ReceivedAt = arrival.ReceivedAt,
        DepartedAt = arrival.DepartedAt,
        ResolvedAt = arrival.ResolvedAt,
        Resolution = arrival.Resolution,
        Lines = [.. arrival.Lines.Select((line, index) => new ArrivalLineRow
        {
            ArrivalId = arrival.Id ?? 0,
            Position = checked((short)(index + 1)),
            Code = line.Code,
            Name = line.Name,
            Unit = line.Unit,
            Expected = line.Expected,
            Received = line.Received,
            Damaged = line.Damaged,
            Batches = ArrivalLineRow.Write(line.Lots),
        })],
    };

    /// <summary>Sosirea din domeniu; null pentru o stare pe care aplicația n-o cunoaște.</summary>
    public Arrival? ToArrival() =>
        ArrivalStatus.TryFrom(Status) is { } status
            ? new Arrival(
                Id: checked((int)Id),
                Number: Number,
                Supplier: Supplier,
                SupplierCui: SupplierCui,
                ExpectedAt: ExpectedAt,
                SlotMinutes: SlotMinutes,
                Dock: Dock,
                Plate: Plate,
                Lines: [.. Lines.OrderBy(line => line.Position).Select(line => new ArrivalLine(line.Code, line.Name, line.Unit, line.Expected, line.Received, line.Damaged, line.Read()))],
                Status: status,
                AnnouncedAt: AnnouncedAt,
                ArrivedAt: ArrivedAt,
                DockedAt: DockedAt,
                ReceivedAt: ReceivedAt,
                DepartedAt: DepartedAt,
                ResolvedAt: ResolvedAt,
                Resolution: Resolution)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<ArrivalRow>
    {
        public void Configure(EntityTypeBuilder<ArrivalRow> arrival)
        {
            arrival.ToTable("arrivals");
            arrival.Property(row => row.Number).HasMaxLength(40);
            arrival.Property(row => row.Supplier).HasMaxLength(120);
            arrival.Property(row => row.SupplierCui).HasMaxLength(20);
            arrival.Property(row => row.Plate).HasMaxLength(20);
            arrival.Property(row => row.Status).HasMaxLength(20);
            arrival.Property(row => row.Resolution).HasMaxLength(Arrival.ResolutionMaxLength);
            arrival.HasMany(row => row.Lines).WithOne().HasForeignKey(line => line.ArrivalId).OnDelete(DeleteBehavior.Cascade);
            arrival.HasIndex(row => row.Number).IsUnique();
            arrival.HasIndex(row => row.ExpectedAt);
            arrival.HasIndex(row => row.Status);
        }
    }
}
