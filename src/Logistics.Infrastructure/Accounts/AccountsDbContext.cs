using Microsoft.EntityFrameworkCore;

namespace Logistics.Infrastructure.Accounts;

/// <summary>Modelul relațional EF Core pentru profilurile și identitățile SSO.</summary>
internal sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserLogin> UserLogins => Set<UserLogin>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.ToTable("users");
        users.HasKey(user => user.Id).HasName("users_pkey");
        users.Property(user => user.Id)
            .HasColumnName("id")
            .HasConversion(id => (long)id, id => checked((int)id))
            .ValueGeneratedOnAdd();
        users.Property(user => user.Name).HasColumnName("name");
        users.Property(user => user.Email).HasColumnName("email");
        users.Property(user => user.NormalizedEmail).HasColumnName("normalized_email");
        users.Property(user => user.Role).HasColumnName("role").HasMaxLength(20);
        users.Property(user => user.SecurityStamp).HasColumnName("security_stamp");
        users.Property(user => user.CreatedAt).HasColumnName("created_at");
        users.Property(user => user.UpdatedAt).HasColumnName("updated_at");
        users.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("users_normalized_email_key");

        var logins = modelBuilder.Entity<UserLogin>();
        logins.ToTable("user_logins");
        logins.HasKey(login => new { login.LoginProvider, login.ProviderKey }).HasName("user_logins_pkey");
        logins.Property(login => login.LoginProvider).HasColumnName("login_provider").IsUnicode(false).HasMaxLength(512);
        logins.Property(login => login.ProviderKey).HasColumnName("provider_key").IsUnicode(false).HasMaxLength(255);
        logins.Property(login => login.ProviderDisplayName).HasColumnName("provider_display_name");
        logins.Property(login => login.UserId).HasColumnName("user_id").HasConversion<long>();
        logins.Property(login => login.CreatedAt).HasColumnName("created_at");
        logins.HasOne(login => login.User).WithMany().HasForeignKey(login => login.UserId).OnDelete(DeleteBehavior.Cascade);
        logins.HasIndex(login => new { login.UserId, login.LoginProvider })
            .IsUnique()
            .HasDatabaseName("user_logins_user_id_login_provider_key");
    }

    public sealed record UserLogin(
        string LoginProvider,
        string ProviderKey,
        string? ProviderDisplayName,
        DateTimeOffset CreatedAt)
    {
        public int UserId { get; init; }

        public User User { get; init; } = null!;
    }
}
