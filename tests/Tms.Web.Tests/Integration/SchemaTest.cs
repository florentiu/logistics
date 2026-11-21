using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Integration;

/// <summary>
/// Schema făcută de <c>migrate</c> (toate scripturile din <c>Infrastructure/Schema</c>, peste o bază
/// goală, ca la o instalare nouă).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SchemaTest(TestDatabase database)
{
    private static readonly string[] UserColumns =
    [
        "id", "name", "email", "password_hash", "role", "created_at", "updated_at",
        "normalized_email", "security_stamp", "access_failed_count", "lockout_end", "lockout_enabled",
    ];

    [Fact]
    public async Task UsersKeepOnlyWhatTheAccountsUse()
    {
        var columns = await database.RowsAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'users' ORDER BY ordinal_position");

        Assert.Equal(UserColumns, columns.Select(c => c!["column_name"]!.GetValue<string>()));
        Assert.Null(await database.ValueAsync<string>("SELECT to_regclass('public.passkeys')::text")); // fără passkey-uri
        Assert.Equal("secrets", await database.ValueAsync<string>("SELECT to_regclass('public.secrets')::text")); // secretele, separat
    }
}
