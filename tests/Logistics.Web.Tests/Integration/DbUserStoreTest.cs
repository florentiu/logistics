using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Logistics.Web.Tests.Integration;

/// <summary>Identitățile de la furnizorul firmei, legate de conturi (<see cref="DbUserStore"/>, tabela user_logins).</summary>
[Collection(DatabaseTests.Name)]
public sealed class DbUserStoreTest(TestDatabase database) : IAsyncLifetime
{
    private const string Entra = "https://login.example.com/firma/v2.0";

    private const string Adfs = "https://adfs.example.com/adfs";

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AnIdentityFindsItsAccountAndGoesAwayWithIt()
    {
        using var store = new DbUserStore(database.Database, TimeProvider.System);
        var ana = await CreateAsync(store, "Ana Pop", "ana.pop@example.com");
        var ion = await CreateAsync(store, "Ion Ionescu", "ion.ionescu@example.com");
        await store.AddLoginAsync(ana, new UserLoginInfo(Adfs, "S-1-5-21-ana", SsoSignIn.ProviderDisplayName), CancellationToken.None);
        await store.AddLoginAsync(ana, new UserLoginInfo(Entra, "ana-sub", SsoSignIn.ProviderDisplayName), CancellationToken.None);

        Assert.Equal("Ana Pop", (await store.FindByLoginAsync(Entra, "ana-sub", CancellationToken.None))!.Name);
        Assert.Null(await store.FindByLoginAsync(Adfs, "ana-sub", CancellationToken.None)); // subiectul e al emitentului lui
        Assert.Equal([Adfs, Entra], (await store.GetLoginsAsync(ana, CancellationToken.None)).Select(login => login.LoginProvider));
        Assert.Empty(await store.GetLoginsAsync(ion, CancellationToken.None));

        // o identitate e a unui singur cont, iar un cont are cel mult una de la fiecare emitent
        await Assert.ThrowsAsync<PostgresException>(() => store.AddLoginAsync(ion, new UserLoginInfo(Entra, "ana-sub", null), CancellationToken.None));
        await Assert.ThrowsAsync<PostgresException>(() => store.AddLoginAsync(ana, new UserLoginInfo(Entra, "alt-sub", null), CancellationToken.None));

        await store.RemoveLoginAsync(ana, Adfs, "S-1-5-21-ana", CancellationToken.None);
        Assert.Equal([Entra], (await store.GetLoginsAsync(ana, CancellationToken.None)).Select(login => login.LoginProvider));

        await store.DeleteAsync(ana, CancellationToken.None);
        Assert.Null(await store.FindByLoginAsync(Entra, "ana-sub", CancellationToken.None));
        Assert.Equal(0, await database.ValueAsync<long>("SELECT count(*) FROM user_logins"));
    }

    private static async Task<User> CreateAsync(DbUserStore store, string name, string email)
    {
        var user = new User(name, email, User.Dispatcher) { NormalizedEmail = email.ToUpperInvariant() };
        await store.CreateAsync(user, CancellationToken.None);

        return user;
    }
}
