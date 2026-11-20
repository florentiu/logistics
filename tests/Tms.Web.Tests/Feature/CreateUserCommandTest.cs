using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Tms.Web.Accounts;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// <c>tms:utilizator</c>: un cont nou, cu parola cerută în terminal (din <c>tms:utilizator</c>
/// al lui Laravel, fără firmă: o instalare e a unei singure firme).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class CreateUserCommandTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task CreatesAnAccountThatCanLogIn()
    {
        var terminal = new FakeTerminal(TmsApp.Password, TmsApp.Password);

        Assert.Equal(0, await RunAsync(terminal, "Ana.Pop@Firma.ro", "--nume=Ana Pop", "--rol", "admin"));

        Assert.Equal(["Parola (cel puțin 12 caractere)", "Parola, din nou"], terminal.Questions);
        Assert.Equal(["Utilizatorul ana.pop@firma.ro (Administrator) e creat."], terminal.Infos);
        var row = await database.RowsAsync("SELECT name, email, role FROM users");
        Assert.Equal("""[{"name":"Ana Pop","email":"ana.pop@firma.ro","role":"admin"}]""", row.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.NotEqual(TmsApp.Password, await database.ValueAsync<string>("SELECT password FROM users"));

        using var browser = app.Browser();
        Assert.Equal("/", (await browser.LoginAsync("ana.pop@firma.ro")).RedirectsTo);
    }

    [Fact]
    public async Task NameAndRoleHaveDefaults()
    {
        Assert.Equal(0, await RunAsync(new FakeTerminal(TmsApp.Password, TmsApp.Password), "ion.ionescu@firma.ro"));

        Assert.Equal("""[{"name":"ion.ionescu","role":"dispecer"}]""", (await database.RowsAsync("SELECT name, role FROM users")).ToJsonString());
    }

    [Theory]
    [InlineData("Rolul: admin sau dispecer.", "ana@firma.ro", "--rol=sef")]
    [InlineData("Câmpul email trebuie să fie o adresă de email validă.", "ana-firma.ro")]
    [InlineData("Valoarea din câmpul email e deja folosită.", "ADMIN@example.com")]
    [InlineData("Câmpul nume poate avea cel mult 120 caractere.", "ana@firma.ro", "--nume=" + "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("Folosire: tms:utilizator <email> [--nume=\"Ana Pop\"] [--rol=dispecer|admin]")]
    [InlineData("Folosire: tms:utilizator <email> [--nume=\"Ana Pop\"] [--rol=dispecer|admin]", "ana@firma.ro", "--firma=acme")]
    public async Task RefusesWhatLaravelRefused(string error, params string[] args)
    {
        await app.AddUserAsync("admin@example.com", "Șef Test", User.Admin);
        var terminal = new FakeTerminal(TmsApp.Password, TmsApp.Password);

        Assert.Equal(1, await RunAsync(terminal, args));

        Assert.Equal([error], terminal.Errors);
        Assert.Empty(terminal.Questions); // parola nu se mai cere
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM users"));
    }

    [Theory]
    [InlineData("scurta-11ch", "scurta-11ch", 1)] // prea scurtă: nu se mai cere a doua oară
    [InlineData(TmsApp.Password, "alta-parola-lunga", 2)]
    public async Task ThePasswordIsLongAndTypedTwice(string first, string second, int questions)
    {
        var terminal = new FakeTerminal(first, second);

        Assert.Equal(1, await RunAsync(terminal, "ana@firma.ro"));

        Assert.Equal(["Parola trebuie să aibă cel puțin 12 caractere și să fie aceeași de două ori."], terminal.Errors);
        Assert.Equal(questions, terminal.Questions.Count);
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM users"));
    }

    private async Task<int> RunAsync(FakeTerminal terminal, params string[] args)
    {
        await using var scope = app.Services.CreateAsyncScope();

        return await new CreateUserCommand(scope.ServiceProvider.GetRequiredService<UserManager<User>>()).RunAsync(args, terminal);
    }

    private sealed class FakeTerminal(params string[] answers) : ITerminal
    {
        private readonly Queue<string> answers = new(answers);

        public List<string> Questions { get; } = [];

        public List<string> Infos { get; } = [];

        public List<string> Errors { get; } = [];

        public string Secret(string question)
        {
            Questions.Add(question);

            return answers.Dequeue();
        }

        public void Info(string message) => Infos.Add(message);

        public void Error(string message) => Errors.Add(message);
    }
}
