using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Tms.Tests.Support;
using Tms.Web.Accounts;
using Tms.Web.Infrastructure;

namespace Tms.Web.Tests.Support;

/// <summary>
/// Aplicația pornită în memorie, pe baza de test (în PHP: testele cu cereri HTTP,
/// <c>TenantFeatureTestCase</c>), cu ceasul oprit la 18.11.2026, 17:00 (<see cref="Clock"/>).
/// Câte una pentru fiecare test: limita de încercări la login și cheile cookie-urilor nu trec
/// de la un test la altul. Are în plus <see cref="ProbeController"/>, doar pentru teste.
/// </summary>
public sealed class TmsApp : WebApplicationFactory<Program>
{
    /// <summary>Ceasul aplicației (și al cookie-urilor); testul îl poate muta.</summary>
    public FakeTimeProvider Clock { get; } = TestClock.At(TestData.Now);

    /// <summary>Parola conturilor de test, ca în PHP.</summary>
    public const string Password = "o-parola-de-test-lunga";

    /// <summary>Un administrator („Șef Test”) și un dispecer („Ana Test”), ca în PHP.</summary>
    public async Task AddUsersAsync()
    {
        await AddUserAsync("admin@example.com", "Șef Test", User.Admin);
        await AddUserAsync("dispecer@example.com", "Ana Test", User.Dispatcher);
    }

    public async Task<User> AddUserAsync(string email, string name, string role, string password = Password)
    {
        await using var scope = Services.CreateAsyncScope();
        var user = new User { Email = email, Name = name, Role = role };
        var created = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(user, password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));

        return user;
    }

    public TestBrowser Browser() => new(this);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{DatabaseServices.ConnectionName}", TestDatabase.ConnectionString);
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            // cheile cookie-urilor doar în memorie: testele nu scriu în ~/.aspnet
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
        });
    }
}
