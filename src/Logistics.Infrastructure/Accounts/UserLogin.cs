using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Accounts;

/// <summary>
/// Legătura unui cont cu o identitate de la furnizorul firmei (tabela user_logins): emitentul
/// (<c>iss</c>) și subiectul (<c>sub</c>) din token. O identitate e a unui singur cont, iar un
/// cont are cel mult o identitate de la fiecare emitent.
/// </summary>
internal sealed record UserLogin(string LoginProvider, string ProviderKey, string? ProviderDisplayName, DateTimeOffset CreatedAt)
{
    public int UserId { get; init; }

    public User User { get; init; } = null!;

    /// <summary>Identitățile de la furnizor (tabela user_logins), cu contul lor: pleacă odată cu el.</summary>
    internal sealed class Table : IEntityTypeConfiguration<UserLogin>
    {
        public void Configure(EntityTypeBuilder<UserLogin> login)
        {
            login.ToTable("user_logins");
            login.HasKey(identity => new { identity.LoginProvider, identity.ProviderKey });
            // în cheie: cu lungime, ca să încapă în indexul oricărui server
            login.Property(identity => identity.LoginProvider).IsUnicode(false).HasMaxLength(512);
            login.Property(identity => identity.ProviderKey).IsUnicode(false).HasMaxLength(255);
            login.Property(identity => identity.UserId).HasConversion<long>();
            login.HasOne(identity => identity.User).WithMany().HasForeignKey(identity => identity.UserId).OnDelete(DeleteBehavior.Cascade);
            login.HasIndex(identity => new { identity.UserId, identity.LoginProvider }).IsUnique();
        }
    }
}
