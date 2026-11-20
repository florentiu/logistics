using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Tms.Shared;

namespace Tms.Web.Accounts;

/// <summary>
/// Un utilizator (tabela users). Rolul: admin (inclusiv Setări și Aspect) sau dispecer.
/// Emailul e numele cu care intră în cont, cu litere mici.
/// </summary>
/// <remarks>
/// Parola și tokenul „Ține-mă minte” se schimbă doar prin <see cref="DbUserStore"/> (Identity).
/// </remarks>
public sealed partial class User
{
    public const string Admin = "admin";

    public const string Dispatcher = "dispecer";

    /// <summary>Rolurile și numele lor.</summary>
    public static IReadOnlyDictionary<string, string> Roles { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string> { [Admin] = "Administrator", [Dispatcher] = "Dispecer" });

    public int Id { get; internal set; }

    public required string Name { get; init; }

    public required string Email { get; init; }

    public required string Role { get; init; }

    /// <summary>Hash-ul parolei: formatul Identity, sau bcrypt dacă a fost pus de Laravel și nu s-a mai intrat de atunci.</summary>
    public string PasswordHash { get; internal set; } = "";

    /// <summary>Tokenul „Ține-mă minte”: se schimbă la ieșire, iar celelalte dispozitive „ținute minte” ies din cont.</summary>
    public string? RememberToken { get; internal set; }

    public bool IsAdmin => Role == Admin;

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

            return (Texts.Left(parts[0], 1) + (parts.Count > 1 ? Texts.Left(parts[1], 1) : "")).ToUpperInvariant();
        }
    }

    /// <summary>Cine face o acțiune, pentru istoric.</summary>
    public Actor Actor => new(Id, Name);

    [GeneratedRegex(@"[\s._@-]+")]
    private static partial Regex Separators();
}
