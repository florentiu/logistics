using Logistics.Domain.Labels;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Labels;

/// <summary>Corecturile de mână ale unei foi (tabela label_overrides): câmpurile schimbate, ca text json.</summary>
internal sealed class LabelOverrideRow
{
    public required string Key { get; set; }

    public required string Fields { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public static LabelOverrideRow From(string key, CorrectedFields fields, DateTimeOffset at) =>
        new() { Key = key, Fields = DbJson.Text(fields.ToJson()), UpdatedAt = at };

    /// <summary>Corecturile din domeniu: câmpurile care nu mai există se lasă deoparte (<see cref="CorrectedFields.Of"/>).</summary>
    public CorrectedFields ToFields() => CorrectedFields.Of(DocumentJson.Read<Dictionary<string, string>>(Fields));

    internal sealed class Table : IEntityTypeConfiguration<LabelOverrideRow>
    {
        public void Configure(EntityTypeBuilder<LabelOverrideRow> label)
        {
            label.ToTable("label_overrides");
            label.HasKey(row => row.Key);
            label.Property(row => row.Key).HasMaxLength(30);
        }
    }
}
