using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Shared;

namespace Logistics.Web.Accounts;

/// <summary>
/// Un utilizator (tabela users). Rolul poate fi admin (inclusiv Setări) sau dispecer.
/// Emailul de profil este unic în forma lui normalizată (<see cref="NormalizedEmail"/>).
/// </summary>
/// <remarks>
/// Numele, emailul și rolul vin de la furnizorul de identitate al firmei și se aduc la zi la
/// fiecare intrare (<see cref="SsoSignIn"/>). Amprenta de securitate o schimbă doar ASP.NET Core
/// Identity, prin <see cref="DbUserStore"/>.
/// </remarks>
public sealed partial class User(string name, string email, string role)
{
    public const string Admin = "admin";

    public const string Dispatcher = "dispecer";

    /// <summary>Rolurile și numele lor.</summary>
    public static IReadOnlyDictionary<string, string> Roles { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string> { [Admin] = "Administrator", [Dispatcher] = "Dispecer" });

    public int Id { get; internal set; }

    public string Name { get; internal set; } = name;

    public string Email { get; internal set; } = email;

    /// <summary>Forma emailului pe care ASP.NET Core Identity verifică unicitatea.</summary>
    public string NormalizedEmail { get; internal set; } = "";

    public string Role { get; internal set; } = role;

    /// <summary>
    /// O schimbare a amprentei invalidează sesiunile cu amprenta veche (<see cref="SessionCookie"/>).
    /// </summary>
    public string SecurityStamp { get; internal set; } = "";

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

    [GeneratedRegex(@"[\s._@-]+")]
    private static partial Regex Separators();
}
