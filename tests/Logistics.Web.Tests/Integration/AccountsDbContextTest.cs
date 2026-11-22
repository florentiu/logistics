using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Logistics.Web.Tests.Integration;

/// <summary>Constrângerile pentru conturi și identități în schema PostgreSQL.</summary>
[Collection(DatabaseTests.Name)]
public sealed class AccountsDbContextTest(TestDatabase database) : IAsyncLifetime
{
    private const string Entra = "https://login.example.com/firma/v2.0";

    private const string Adfs = "https://adfs.example.com/adfs";

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AnIdentityFindsItsAccountAndGoesAwayWithIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<AccountsDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options;
        await using var context = new AccountsDbContext(options);
        var now = TimeProvider.System.GetUtcNow();
        var ana = User.Create("Ana Pop", "ana.pop@example.com", User.Dispatcher, now);
        var ion = User.Create("Ion Ionescu", "ion.ionescu@example.com", User.Dispatcher, now);
        context.Users.AddRange(ana, ion);
        context.UserLogins.AddRange(
            new AccountsDbContext.UserLogin(Adfs, "S-1-5-21-ana", null, now) { User = ana },
            new AccountsDbContext.UserLogin(Entra, "ana-sub", null, now) { User = ana });
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();

        var name = await context.UserLogins.Where(login => login.LoginProvider == Entra && login.ProviderKey == "ana-sub")
            .Select(login => login.User.Name).SingleAsync(cancellationToken);
        Assert.Equal("Ana Pop", name);

        // Fiecare identitate aparține unui singur cont. Un cont are cel mult o identitate per emitent.
        context.UserLogins.Add(new AccountsDbContext.UserLogin(Entra, "ana-sub", null, now) { UserId = ion.Id });
        var ownedByAna = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken));
        Assert.Equal("user_logins_pkey", Assert.IsType<PostgresException>(ownedByAna.InnerException).ConstraintName);
        context.ChangeTracker.Clear();
        context.UserLogins.Add(new AccountsDbContext.UserLogin(Entra, "alt-sub", null, now) { UserId = ana.Id });
        var sameIssuer = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken));
        Assert.Equal("user_logins_user_id_login_provider_key", Assert.IsType<PostgresException>(sameIssuer.InnerException).ConstraintName);
        context.ChangeTracker.Clear();

        Assert.Equal(1, await context.Users.Where(user => user.Id == ana.Id).ExecuteDeleteAsync(cancellationToken));
        Assert.False(await context.UserLogins.AnyAsync(cancellationToken));
    }
}
