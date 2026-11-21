using Dapper;
using Logistics.Web.Infrastructure;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Schema făcută de <c>migrate</c> (toate scripturile din <c>Infrastructure/Schema</c>, peste o bază
/// goală, ca la o instalare nouă).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SchemaTest(TestDatabase database)
{
    private static readonly string[] UserColumns =
    [
        "id", "name", "email", "normalized_email", "password_hash", "role", "security_stamp",
        "access_failed_count", "lockout_end", "lockout_enabled", "created_at", "updated_at",
    ];

    [Fact]
    public async Task UsersHaveTheColumnsOfAspNetCoreIdentity()
    {
        var columns = await database.RowsAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'users' ORDER BY ordinal_position");

        Assert.Equal(UserColumns, columns.Select(c => c!["column_name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TimesAreMomentsDaysAreDatesAndDocumentsAreJson()
    {
        var types = await database.RowsAsync(
            "SELECT data_type, count(*)::int AS n FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> 'schemaversions' GROUP BY data_type");
        var counts = types.ToDictionary(t => t!["data_type"]!.GetValue<string>(), t => t!["n"]!.GetValue<int>());

        Assert.False(counts.ContainsKey("timestamp without time zone")); // orele, doar ca momente
        Assert.True(counts["timestamp with time zone"] > 20);
        Assert.Equal(4, counts["date"]); // ziua planului (și a rândurilor lui), a încărcării, a expedierii

        var documents = await database.RowsAsync(
            "SELECT table_name || '.' || column_name AS name FROM information_schema.columns WHERE table_schema = 'public' AND data_type = 'json' ORDER BY 1");
        Assert.Equal(
            ["history.details", "label_overrides.fields", "orders.lines", "orders.packages", "road_routes.geometry", "settings.value"],
            documents.Select(d => d!["name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TheDatabaseRemembersEachScriptByItsFileName()
    {
        var ran = await database.RowsAsync("SELECT scriptname FROM schemaversions ORDER BY schemaversionsid");
        var names = ran.Select(r => r!["scriptname"]!.GetValue<string>()).ToList();

        Assert.Equal(Migrator.Scripts().Select(s => s.Name), names);
        Assert.All(names, name => Assert.Matches(@"^\d{4}_[a-z0-9_]+\.sql$", name)); // fără numele proiectului
    }

    [Fact]
    public async Task ADatabaseWithAnOlderSchemaIsRefusedUntouched()
    {
        var builder = new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString) { Database = "logistics_old_schema_test" };
        await using (var admin = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString) { Database = "postgres" }.ConnectionString))
        {
            await admin.ExecuteAsync($"DROP DATABASE IF EXISTS \"{builder.Database}\"");
            await admin.ExecuteAsync($"CREATE DATABASE \"{builder.Database}\"");
        }
        await using (var old = new NpgsqlConnection(builder.ConnectionString))
        {
            await old.ExecuteAsync(
                """
                CREATE TABLE schemaversions (schemaversionsid serial PRIMARY KEY, scriptname varchar(255) NOT NULL, applied timestamp NOT NULL);
                INSERT INTO schemaversions (scriptname, applied) VALUES ('0001_schema.sql', now());
                """);
        }

        var error = Assert.Throws<InvalidOperationException>(() => new Migrator(builder.ConnectionString, NullLogger<Migrator>.Instance).Run());
        Assert.Contains("0001_schema.sql", error.Message, StringComparison.Ordinal);

        await using var check = new NpgsqlConnection(builder.ConnectionString);
        Assert.Null(await check.ExecuteScalarAsync<string>("SELECT to_regclass('public.users')::text")); // nimic nou în ea
        NpgsqlConnection.ClearAllPools();
        await using var cleanup = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString) { Database = "postgres" }.ConnectionString);
        await cleanup.ExecuteAsync($"DROP DATABASE IF EXISTS \"{builder.Database}\" WITH (FORCE)");
    }
}
