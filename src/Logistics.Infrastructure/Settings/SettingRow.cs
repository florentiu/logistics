using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Settings;

/// <summary>
/// Un document de setări (tabela settings), după nume: „planning” (regulile planificării,
/// transportatorii, firma) și „dashboard” (aranjarea panoului principal). Valoarea e text json.
/// </summary>
internal sealed class SettingRow
{
    public required string Name { get; set; }

    public required string Value { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<SettingRow>
    {
        public void Configure(EntityTypeBuilder<SettingRow> setting)
        {
            setting.ToTable("settings");
            setting.HasKey(row => row.Name);
            setting.Property(row => row.Name).HasMaxLength(40);
        }
    }
}
