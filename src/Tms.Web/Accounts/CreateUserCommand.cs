using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Tms.Shared;

namespace Tms.Web.Accounts;

/// <summary>
/// Un cont nou. Parola se cere în terminal (nu se vede și nu rămâne în istoricul comenzilor).
/// <code>dotnet Tms.Web.dll tms:utilizator ana@firma.ro --nume="Ana Pop" --rol=admin</code>
/// </summary>
/// <remarks>
/// Emailul se salvează cu litere mici: la intrare se caută așa. În Laravel se salva cum era
/// scris, deci un cont cu majuscule în email nu putea intra.
/// </remarks>
public sealed class CreateUserCommand(UserManager<User> users)
{
    public const string Name = "tms:utilizator";

    public const int MinimumPasswordLength = 12;

    private const string Usage = $"Folosire: {Name} <email> [--nume=\"Ana Pop\"] [--rol=dispecer|admin]";

    public async Task<int> RunAsync(IReadOnlyList<string> args, ITerminal terminal)
    {
        if (Parse(args) is not ({ } typed, var nameOption, var role))
        {
            terminal.Error(Usage);

            return 1;
        }
        if (!User.Roles.ContainsKey(role))
        {
            terminal.Error($"Rolul: {string.Join(" sau ", User.Roles.Keys)}.");

            return 1;
        }

        var email = typed.ToLowerInvariant();
        var name = nameOption is { Length: > 0 } ? nameOption : typed.Split('@')[0]; // implicit, partea dinaintea @
        if (await FirstErrorAsync(email, name).ConfigureAwait(false) is { } error)
        {
            terminal.Error(error);

            return 1;
        }

        var password = terminal.Secret($"Parola (cel puțin {MinimumPasswordLength} caractere)");
        if (Texts.Length(password) < MinimumPasswordLength || password != terminal.Secret("Parola, din nou"))
        {
            terminal.Error($"Parola trebuie să aibă cel puțin {MinimumPasswordLength} caractere și să fie aceeași de două ori.");

            return 1;
        }

        var user = new User { Name = name, Email = email, Role = role };
        var created = await users.CreateAsync(user, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            terminal.Error(string.Join(" ", created.Errors.Select(e => e.Description)));

            return 1;
        }
        terminal.Info($"Utilizatorul {user.Email} ({user.RoleTitle}) e creat.");

        return 0;
    }

    /// <summary>Prima problemă, ca la validatorul din Laravel: întâi emailul, apoi numele.</summary>
    private async Task<string?> FirstErrorAsync(string email, string name)
    {
        if (Texts.Trim(email).Length == 0)
        {
            return "Completează câmpul email.";
        }
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            return "Câmpul email trebuie să fie o adresă de email validă.";
        }
        if (Texts.Length(email) > 254)
        {
            return "Câmpul email poate avea cel mult 254 caractere.";
        }
        if (await users.FindByNameAsync(email).ConfigureAwait(false) is not null)
        {
            return "Valoarea din câmpul email e deja folosită.";
        }
        if (Texts.Trim(name).Length == 0)
        {
            return "Completează câmpul nume.";
        }

        return Texts.Length(name) > 120 ? "Câmpul nume poate avea cel mult 120 caractere." : null;
    }

    // <email> [--nume=X | --nume X] [--rol=X | --rol X]; altceva: null
    private static (string? Email, string? Name, string Role)? Parse(IReadOnlyList<string> args)
    {
        string? email = null;
        string? name = null;
        var role = User.Dispatcher;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (email is not null)
                {
                    return null;
                }
                email = arg;
                continue;
            }
            var (option, value) = arg.IndexOf('=', StringComparison.Ordinal) is var equals and > 0
                ? (arg[2..equals], arg[(equals + 1)..])
                : (arg[2..], i + 1 < args.Count ? args[++i] : null);
            switch (option)
            {
                case "nume" when value is not null:
                    name = value;
                    break;
                case "rol" when value is not null:
                    role = value;
                    break;
                default:
                    return null;
            }
        }

        return email is null ? null : (email, name, role);
    }
}

/// <summary>Terminalul unei comenzi: întrebări cu răspuns ascuns, mesaje, erori.</summary>
public interface ITerminal
{
    /// <summary>Un răspuns care nu se vede pe ecran (o parolă).</summary>
    string Secret(string question);

    void Info(string message);

    void Error(string message);
}

/// <summary>Consola: răspunsul ascuns se citește tastă cu tastă, fără ecou.</summary>
public sealed class ConsoleTerminal : ITerminal
{
    public string Secret(string question)
    {
        Console.Write($" {question}:{Environment.NewLine} > ");
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        var text = new System.Text.StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                text.Length = Math.Max(0, text.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }
        Console.WriteLine();

        return text.ToString();
    }

    public void Info(string message) => Console.WriteLine(message);

    public void Error(string message) => Console.Error.WriteLine(message);
}
