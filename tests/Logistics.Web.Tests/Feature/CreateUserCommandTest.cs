using Logistics.Web.Infrastructure;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// <c>users create</c>: un cont nou, cu parola cerută în terminal. Emailul și parola le verifică
/// ASP.NET Core Identity; numele și rolul, comanda.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class CreateUserCommandTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task CreatesAnAccountThatCanLogIn()
    {
        var terminal = new TestTerminal(TestApp.Password, TestApp.Password);

        Assert.Equal(0, await RunAsync(terminal, "users", "create", "Ana.Pop@Firma.ro", "--name", "Ana Pop", "--role", "admin"));

        Assert.Equal(["Parola", "Parola, din nou"], terminal.Questions);
        Assert.Equal(["Contul Ana.Pop@Firma.ro (Administrator) e creat."], terminal.Lines);
        var row = await database.RowsAsync("SELECT name, email, normalized_email, role FROM users");
        Assert.Equal("""[{"name":"Ana Pop","email":"Ana.Pop@Firma.ro","normalized_email":"ANA.POP@FIRMA.RO","role":"admin"}]""", row.ToJsonString());
        Assert.StartsWith("AQAAAA", await database.ValueAsync<string>("SELECT password_hash FROM users"), StringComparison.Ordinal); // formatul Identity (v3)

        using var browser = app.Browser();
        Assert.Equal("/", (await browser.LoginAsync("ana.pop@firma.ro")).RedirectsTo); // emailul se caută oricum ar fi scris
    }

    [Fact]
    public async Task NameAndRoleHaveDefaults()
    {
        Assert.Equal(0, await RunAsync(new TestTerminal(TestApp.Password, TestApp.Password), "users", "create", "ion.ionescu@firma.ro"));

        Assert.Equal("""[{"name":"ion.ionescu","role":"dispecer"}]""", (await database.RowsAsync("SELECT name, role FROM users")).ToJsonString());
    }

    [Theory]
    [InlineData("„ana-firma.ro” nu e o adresă de email.", "ana-firma.ro")]
    [InlineData("Există deja un cont cu emailul ADMIN@example.com.", "ADMIN@example.com")]
    public async Task IdentityRefusesTheEmailBeforeAskingForThePassword(string error, string email)
    {
        await app.AddUserAsync("admin@example.com", "Șef Test", Logistics.Web.Accounts.User.Admin);
        var terminal = new TestTerminal(TestApp.Password, TestApp.Password);

        Assert.Equal(1, await RunAsync(terminal, "users", "create", email));

        Assert.Equal([error], terminal.Errors);
        Assert.Empty(terminal.Questions);
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM users"));
    }

    [Theory]
    [InlineData("sef", "--role", "sef")]
    [InlineData("--company", "--company", "acme")]
    [InlineData("Numele trebuie să aibă între 1 și 120 de caractere.", "--name", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task TheCommandLineRefusesWrongOptions(string mentioned, params string[] options)
    {
        var terminal = new TestTerminal(TestApp.Password, TestApp.Password);

        Assert.Equal(1, await RunAsync(terminal, ["users", "create", "ana@firma.ro", .. options]));

        Assert.Contains(terminal.Errors, line => line.Contains(mentioned, StringComparison.Ordinal));
        Assert.Empty(terminal.Questions);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM users"));
    }

    [Theory]
    [InlineData("scurta-11ch", "scurta-11ch", "Parola trebuie să aibă cel puțin 12 caractere.", 1)] // prea scurtă: nu se mai cere a doua oară
    [InlineData(TestApp.Password, "alta-parola-lunga", "Parolele nu sunt la fel.", 2)]
    public async Task ThePasswordIsLongAndTypedTwice(string first, string second, string error, int questions)
    {
        var terminal = new TestTerminal(first, second);

        Assert.Equal(1, await RunAsync(terminal, "users", "create", "ana@firma.ro"));

        Assert.Equal([error], terminal.Errors);
        Assert.Equal(questions, terminal.Questions.Count);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM users"));
    }

    private Task<int> RunAsync(TestTerminal terminal, params string[] args) => InstallationCommands.RunAsync(app.Services, args, terminal);
}
