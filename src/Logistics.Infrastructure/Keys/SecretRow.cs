using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Keys;

/// <summary>
/// Un secret al firmei (tabela secrets): cheia API a unui transportator, tokenul webhook-ului.
/// Valoarea e protejată cu Data Protection (<see cref="DbSecrets"/>).
/// </summary>
internal sealed class SecretRow
{
    public required string Name { get; set; }

    public required string Value { get; set; }

    internal sealed class Table : IEntityTypeConfiguration<SecretRow>
    {
        public void Configure(EntityTypeBuilder<SecretRow> secret)
        {
            secret.ToTable("secrets");
            secret.HasKey(row => row.Name);
            secret.Property(row => row.Name).HasMaxLength(100);
        }
    }
}
