using Logistics.Infrastructure.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Logistics.Web.Tests.Integration;

/// <summary>Constrângerile pentru conturi și identități în schema bazei.</summary>
[Collection(DatabaseTests.Name)]
public sealed class AccountsDbContextTest(TestDatabase database) : IAsyncLifetime
{
    private const string Entra = FakeIdentityProvider.DefaultIssuer;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AnIdentityFindsItsAccountAndGoesAwayWithIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var context = await database.Contexts.CreateDbContextAsync(cancellationToken);
        var now = TimeProvider.System.GetUtcNow();
        var ana = User.Create("Ana Pop", "ana.pop@example.com", User.Dispatcher, now);
        var ion = User.Create("Ion Ionescu", "ion.ionescu@example.com", User.Dispatcher, now);
        context.Users.AddRange(ana, ion);
        context.UserLogins.AddRange(
            new UserLogin(FakeIdentityProvider.OtherIssuer, "alt-tenant-sub", null, now) { User = ana },
            new UserLogin(Entra, "ana-sub", null, now) { User = ana });
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();

        var name = await context.UserLogins.Where(login => login.LoginProvider == Entra && login.ProviderKey == "ana-sub")
            .Select(login => login.User.Name).SingleAsync(cancellationToken);
        Assert.Equal("Ana Pop", name);

        // Fiecare identitate aparține unui singur cont. Un cont are cel mult o identitate per emitent.
        context.UserLogins.Add(new UserLogin(Entra, "ana-sub", null, now) { UserId = ion.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken));
        context.ChangeTracker.Clear();
        context.UserLogins.Add(new UserLogin(Entra, "alt-sub", null, now) { UserId = ana.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken));
        context.ChangeTracker.Clear();

        Assert.Equal(1, await context.Users.Where(user => user.Id == ana.Id).ExecuteDeleteAsync(cancellationToken));
        Assert.False(await context.UserLogins.AnyAsync(cancellationToken));
    }
}
