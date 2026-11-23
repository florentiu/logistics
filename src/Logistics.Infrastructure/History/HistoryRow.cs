using System.Text.Json;
using Logistics.Domain.History;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.History;

/// <summary>
/// O acțiune din istoric (tabela history), cu detaliile ca text json. <see cref="UserId"/> nu e
/// cheie străină: contul poate dispărea, istoricul rămâne (cu numele de atunci).
/// </summary>
internal sealed class HistoryRow
{
    public long Id { get; set; }

    public DateTimeOffset At { get; set; }

    public long? UserId { get; set; }

    public required string UserName { get; set; }

    public required string Action { get; set; }

    public required string Subject { get; set; }

    public required string Details { get; set; }

    public static HistoryRow From(Entry entry) => new()
    {
        At = entry.At,
        UserId = entry.Actor.Id,
        UserName = entry.Actor.Name,
        Action = entry.Action.Value,
        Subject = entry.Subject,
        Details = DbJson.Text(entry.Details),
    };

    /// <summary>Acțiunea din domeniu; null pentru o acțiune pe care aplicația n-o mai cunoaște sau cu detaliile în altă formă.</summary>
    public Entry? ToEntry() =>
        HistoryAction.TryFrom(Action) is { } action && DbJson.Parse(Details) is { ValueKind: JsonValueKind.Object or JsonValueKind.Array } details
            ? new Entry(At, new Actor(UserId is { } id ? checked((int)id) : null, UserName), action, Subject, details)
            : null;

    internal sealed class Table : IEntityTypeConfiguration<HistoryRow>
    {
        public void Configure(EntityTypeBuilder<HistoryRow> entry)
        {
            entry.ToTable("history");
            entry.Property(row => row.Action).HasMaxLength(40);
            entry.Property(row => row.Subject).HasMaxLength(40);
            entry.HasIndex(row => row.At);
            entry.HasIndex(row => row.Subject);
        }
    }
}
