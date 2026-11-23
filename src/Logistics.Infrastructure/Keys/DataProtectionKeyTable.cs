using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Keys;

/// <summary>
/// Cheile ASP.NET Data Protection (data_protection_keys), fiecare criptată cu certificatul
/// instalării, care nu stă în bază: o copie a bazei singură nu le poate citi.
/// </summary>
internal sealed class DataProtectionKeyTable : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> key) => key.ToTable("data_protection_keys");
}
