using Logistics.Domain.Containers;
using Logistics.Domain.Geo;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Containers;

/// <summary>
/// Un container urmărit (tabela containers). Fiecare salvare crește <see cref="Version"/>; una
/// peste o versiune veche e refuzată. Textele venite de la surse (nume, problema) nu au o lungime
/// maximă: nu le alegem noi.
/// </summary>
internal sealed class ContainerRow
{
    public long Id { get; set; }

    public required string Number { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    public required string AddedBy { get; set; }

    public bool Active { get; set; }

    public string? Source { get; set; }

    public DateTimeOffset? SourceSince { get; set; }

    public string? LineCode { get; set; }

    public string? LineName { get; set; }

    public string? OriginCode { get; set; }

    public string? OriginName { get; set; }

    public double? OriginLat { get; set; }

    public double? OriginLng { get; set; }

    public string? DestinationCode { get; set; }

    public string? DestinationName { get; set; }

    public double? DestinationLat { get; set; }

    public double? DestinationLng { get; set; }

    public DateTimeOffset? Eta { get; set; }

    public DateTimeOffset? Ata { get; set; }

    public DateTimeOffset? DeliveredAt { get; set; }

    public string? LastResult { get; set; }

    public string Problem { get; set; } = "";

    public DateTimeOffset? CheckedAt { get; set; }

    public DateTimeOffset? AskAgainAt { get; set; }

    public int Version { get; set; }

    public static ContainerRow From(TrackedContainer container) => new()
    {
        Id = container.Id ?? 0,
        Number = container.Number.Value,
        AddedAt = container.AddedAt,
        AddedBy = container.AddedBy,
        Active = container.Active,
        Source = container.Source,
        SourceSince = container.SourceSince,
        LineCode = container.Line?.Code,
        LineName = container.Line?.Name,
        OriginCode = container.Origin?.Code,
        OriginName = container.Origin?.Name,
        OriginLat = container.Origin?.Location?.Lat,
        OriginLng = container.Origin?.Location?.Lng,
        DestinationCode = container.Destination?.Code,
        DestinationName = container.Destination?.Name,
        DestinationLat = container.Destination?.Location?.Lat,
        DestinationLng = container.Destination?.Location?.Lng,
        Eta = container.Eta,
        Ata = container.Ata,
        DeliveredAt = container.DeliveredAt,
        LastResult = container.LastResult?.ToString(),
        Problem = container.Problem,
        CheckedAt = container.CheckedAt,
        AskAgainAt = container.AskAgainAt,
        Version = container.Version,
    };

    public TrackedContainer ToContainer() => new()
    {
        Id = checked((int)Id),
        Number = ContainerNumber.Parse(Number),
        AddedAt = AddedAt,
        AddedBy = AddedBy,
        Active = Active,
        Source = Source,
        SourceSince = SourceSince,
        Line = LineCode is null ? null : new ShippingLine(LineCode, LineName ?? LineCode),
        Origin = Place(OriginCode, OriginName, OriginLat, OriginLng),
        Destination = Place(DestinationCode, DestinationName, DestinationLat, DestinationLng),
        Eta = Eta,
        Ata = Ata,
        DeliveredAt = DeliveredAt,
        // un rezultat pe care aplicația nu-l mai știe e ca neîntrebat
        LastResult = Enum.TryParse<SourceResult>(LastResult, out var result) ? result : null,
        Problem = Problem,
        CheckedAt = CheckedAt,
        AskAgainAt = AskAgainAt,
        Version = Version,
    };

    /// <summary>Portul unei coloane (cod, nume, loc); fără nume, niciunul.</summary>
    public static Port? Place(string? code, string? name, double? lat, double? lng) =>
        name is null ? null : new Port(code ?? "", name, lat is { } latitude && lng is { } longitude ? new Point(latitude, longitude) : null);

    internal sealed class Table : IEntityTypeConfiguration<ContainerRow>
    {
        public void Configure(EntityTypeBuilder<ContainerRow> container)
        {
            container.ToTable("containers");
            container.Property(row => row.Number).HasMaxLength(11);
            container.Property(row => row.Source).HasMaxLength(30);
            container.Property(row => row.LastResult).HasMaxLength(20);
            container.Property(row => row.Version).IsConcurrencyToken();
            container.HasIndex(row => row.Number).IsUnique();
            container.HasIndex(row => new { row.Source, row.SourceSince });
        }
    }
}
