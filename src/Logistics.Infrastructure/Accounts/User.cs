using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Logistics.Domain.Shared;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistics.Infrastructure.Accounts;

/// <summary>
/// Un utilizator (tabela users). Rolul poate fi admin (inclusiv Setări), șef de depozit (inclusiv
/// configurația depozitului) sau dispecer.
/// Emailul de profil este unic în forma lui normalizată (<see cref="NormalizedEmail"/>).
/// </summary>
/// <remarks>
/// Numele, emailul și rolul vin de la furnizorul de identitate al firmei și se aduc la zi la
/// fiecare intrare (<c>SsoSignIn</c> (web)).
/// </remarks>
public sealed partial class User(string name, string email, string role)
{
    public const string Admin = "admin";

    public const string WarehouseManager = "sef-depozit";

    public const string Dispatcher = "dispecer";

    /// <summary>Rolurile și numele lor, de la cel cu cele mai multe drepturi (cine le are pe mai multe îl primește pe primul).</summary>
    public static IReadOnlyDictionary<string, string> Roles { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string> { [Admin] = "Administrator", [WarehouseManager] = "Șef depozit", [Dispatcher] = "Dispecer" });

    public int Id { get; internal set; }

    public string Name { get; internal set; } = name;

    public string Email { get; internal set; } = email;

    /// <summary>Forma emailului folosită de constrângerea de unicitate.</summary>
    public string NormalizedEmail { get; internal set; } = "";

    public string Role { get; internal set; } = role;

    /// <summary>
    /// O schimbare a amprentei invalidează sesiunile cu amprenta veche (<c>SessionCookie</c> (web)).
    /// </summary>
    public string SecurityStamp { get; internal set; } = "";

    internal DateTimeOffset CreatedAt { get; set; }

    internal DateTimeOffset UpdatedAt { get; set; }

    public string RoleTitle => Roles.TryGetValue(Role, out var title) ? title : Role;

    /// <summary>Cum apare în aplicație: numele sau, dacă nu are, emailul.</summary>
    public string DisplayName => Name.Length > 0 ? Name : Email;

    /// <summary>Inițialele din bara de sus: „ȘT” pentru „Șef Test”, „AD” pentru „ana.dobre@firma.ro”.</summary>
    public string Initials
    {
        get
        {
            var parts = Separators().Split(DisplayName).Where(p => p.Length > 0).ToList();
            if (parts.Count == 0)
            {
                return "?";
            }

            return (StringInfo.GetNextTextElement(parts[0]) + (parts.Count > 1 ? StringInfo.GetNextTextElement(parts[1]) : "")).ToUpperInvariant();
        }
    }

    /// <summary>Cine face o acțiune, pentru istoric.</summary>
    public Actor Actor => new(Id, Name);

    internal static User Create(string name, string email, string role, DateTimeOffset now) => new(name, email, role)
    {
        NormalizedEmail = NormalizeEmail(email),
        SecurityStamp = NewSecurityStamp(),
        CreatedAt = now,
        UpdatedAt = now,
    };

    internal void UpdateProfile(string name, string email, string role, DateTimeOffset now)
    {
        if (Role != role)
        {
            Role = role;
            SecurityStamp = NewSecurityStamp();
        }

        Name = name;
        Email = email;
        NormalizedEmail = NormalizeEmail(email);
        UpdatedAt = now;
    }

    private static string NewSecurityStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(20));

    private static string NormalizeEmail(string email) => email.Normalize().ToUpperInvariant();

    [GeneratedRegex(@"[\s._@-]+")]
    private static partial Regex Separators();

    /// <summary>Conturile (tabela users): emailul normalizat e unic.</summary>
    internal sealed class Table : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> user)
        {
            user.ToTable("users");
            user.HasKey(account => account.Id);
            user.Property(account => account.Id).HasConversion(id => (long)id, id => checked((int)id)).ValueGeneratedOnAdd();
            user.Property(account => account.Name);
            user.Property(account => account.Email);
            user.Property(account => account.NormalizedEmail);
            user.Property(account => account.Role).HasMaxLength(20);
            user.Property(account => account.SecurityStamp);
            user.Property(account => account.CreatedAt);
            user.Property(account => account.UpdatedAt);
            user.HasIndex(account => account.NormalizedEmail).IsUnique();
        }
    }
}
