using System.Globalization;
using System.Text.Json.Nodes;
using Dapper;
using Logistics.Host.Infrastructure;
using Logistics.Kernel;
using Logistics.Platform.Data;
using Logistics.Tests.Support;
using Logistics.Warehouse.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Logistics.Host.Tests.Support;

/// <summary>
/// Baza PostgreSQL a testelor (<c>logistics_dotnet_test</c>, sau cea din <c>LOGISTICS_TEST_DATABASE</c>).
/// La pornire se creează dacă lipsește și se refac tabelele din migrări (Migrator), de la zero.
/// Înaintea fiecărui test, <see cref="ResetAsync"/> golește tabelele și pornește id-urile de la 1,
/// ca rezultatele să fie aceleași la fiecare rulare.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    private const string Local = "Host=127.0.0.1;Port=5434;Database=logistics_dotnet_test;Username=logistics;Password=logistics-local";

    /// <summary>Șirul de conexiune la baza de test (și pentru aplicația pornită în teste, <see cref="TestApp"/>).</summary>
    public static string ConnectionString { get; } = Environment.GetEnvironmentVariable("LOGISTICS_TEST_DATABASE") ?? Local;

    private readonly string connectionString = ConnectionString;

    private NpgsqlDataSource? source;

    public Database Database => new(Source);

    private NpgsqlDataSource Source => source ?? throw new InvalidOperationException("Baza de test nu e pornită.");

    public async ValueTask InitializeAsync()
    {
        await CreateIfMissingAsync().ConfigureAwait(false);
        source = NpgsqlDataSource.Create(connectionString);
        await ExecuteAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public").ConfigureAwait(false);
        new Migrator(connectionString, NullLogger<Migrator>.Instance).Run();
    }

    public async ValueTask DisposeAsync()
    {
        if (source is not null)
        {
            await source.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Toate tabelele goale, cu numerotarea de la 1 (în afară de jurnalul migrărilor).</summary>
    public async Task ResetAsync()
    {
        await using var connection = await Source.OpenConnectionAsync().ConfigureAwait(false);
        var tables = await connection.QueryAsync<string>(
            "SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> 'schemaversions'").ConfigureAwait(false);
        await connection.ExecuteAsync($"TRUNCATE {string.Join(", ", tables.Select(t => $"\"{t}\""))} RESTART IDENTITY CASCADE").ConfigureAwait(false);
    }

    /// <summary>Datele fixe ale testelor (flota și comenzile, din tests/Support/fixtures).</summary>
    public async Task LoadFixtureAsync()
    {
        await InsertJsonAsync("vehicles", "fleet").ConfigureAwait(false);
        await InsertJsonAsync("orders", "orders").ConfigureAwait(false);
    }

    /// <summary>Un rând scris direct în tabelă (rânduri vechi sau stricate, pe care aplicația nu le-ar scrie).</summary>
    public async Task ExecuteAsync(string sql, object? parameters = null)
    {
        await using var connection = await Source.OpenConnectionAsync().ConfigureAwait(false);
        await connection.ExecuteAsync(sql, parameters).ConfigureAwait(false);
    }

    /// <summary>
    /// De acum până la <c>DisposeAsync</c>, baza refuză rândurile noi din <paramref name="table"/>
    /// pentru care <paramref name="when"/> (o condiție SQL pe <c>NEW</c>) e adevărată: o eroare a
    /// bazei la un pas anume, ca o cădere la mijlocul unui caz de utilizare.
    /// </summary>
    /// <example><c>await using var _ = await database.RefuseInsertsAsync("history", "NEW.action = 'pick.done'");</c></example>
    public async Task<IAsyncDisposable> RefuseInsertsAsync(string table, string when)
    {
        await ExecuteAsync(
            $"""
            CREATE FUNCTION test_refused() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Refuzat în test: %', TG_TABLE_NAME; END $$;
            CREATE TRIGGER test_refused BEFORE INSERT ON "{table}" FOR EACH ROW WHEN ({when}) EXECUTE FUNCTION test_refused();
            """).ConfigureAwait(false);

        return new Refusal(this);
    }

    /// <summary>
    /// Ține stocul produsului ocupat până la <c>DisposeAsync</c>, ca un alt caz de utilizare care
    /// lucrează pe el (aceeași blocare ca <see cref="DbWarehouseRepository.LockAsync"/>): pașii
    /// care îl cer stau la rând. Așa testul hotărăște ordinea, nu norocul.
    /// </summary>
    public async Task<IAsyncDisposable> HoldStockAsync(string productCode)
    {
        var connection = await Source.OpenConnectionAsync().ConfigureAwait(false);
        var key = new { space = DbWarehouseRepository.LockSpace, key = DbWarehouseRepository.LockKey(productCode) };
        await connection.ExecuteAsync("SELECT pg_advisory_lock(@space, @key)", key).ConfigureAwait(false);

        return new StockHold(connection, key);
    }

    /// <summary>Așteaptă până stau la rând <paramref name="count"/> pași (pe stocul ținut), cel mult 10 secunde.</summary>
    public async Task WaitingForStockAsync(int count)
    {
        for (var tries = 0; ; tries++)
        {
            var waiting = await ValueAsync<int>(
                """
                SELECT count(*)::int FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                """).ConfigureAwait(false);
            if (waiting >= count)
            {
                return;
            }
            if (tries == 500)
            {
                throw new TimeoutException($"Ar fi trebuit să stea la rând {count} pași; stau {waiting}.");
            }
            await Task.Delay(20).ConfigureAwait(false);
        }
    }

    public async Task<T?> ValueAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = await Source.OpenConnectionAsync().ConfigureAwait(false);

        return await connection.ExecuteScalarAsync<T>(sql, parameters).ConfigureAwait(false);
    }

    /// <summary>
    /// Rândurile ca JSON, ușor de citit în teste: orele în ora României, ca text
    /// <c>yyyy-MM-dd HH:mm:ss</c>; zilele ca <c>yyyy-MM-dd</c>; documentele json ca text; numerele
    /// ca numere; NULL ca null.
    /// </summary>
    public async Task<JsonArray> RowsAsync(string sql, object? parameters = null)
    {
        await using var connection = await Source.OpenConnectionAsync().ConfigureAwait(false);
        await using var reader = await connection.ExecuteReaderAsync(sql, parameters).ConfigureAwait(false);
        var rows = new JsonArray();
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var row = new JsonObject();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = await reader.IsDBNullAsync(i).ConfigureAwait(false) ? null : Value(reader.GetDataTypeName(i), reader.GetValue(i));
            }
            rows.Add(row);
        }

        return rows;
    }

    private static JsonNode? Value(string type, object value) => (type, value) switch
    {
        ("timestamp with time zone", DateTime utc) => RomanianClock.Of(new DateTimeOffset(utc)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        (_, DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        (_, string text) => text,
        (_, long number) => number,
        (_, int number) => number,
        (_, short number) => number,
        (_, double number) => number,
        (_, decimal number) => number,
        (_, bool flag) => flag,
        _ => throw new NotSupportedException($"Tip de coloană neașteptat: {type} ({value.GetType().Name})"),
    };

    /// <summary>
    /// Fișierul JSON (o listă de rânduri) pus în tabelă așa cum e; baza face conversiile (orele,
    /// fără fus, pe ora României: fusul bazei de test).
    /// </summary>
    private async Task InsertJsonAsync(string table, string fixture)
    {
        var json = await File.ReadAllTextAsync(Path.Combine(Repository.Root, "tests", "Support", "fixtures", $"{fixture}.json")).ConfigureAwait(false);
        var columns = JsonNode.Parse(json)!.AsArray().SelectMany(r => r!.AsObject().Select(c => c.Key)).Distinct().Select(c => $"\"{c}\"");
        var list = string.Join(", ", columns);
        await ExecuteAsync(
            $"INSERT INTO {table} ({list}) SELECT {list} FROM json_populate_recordset(NULL::{table}, @json::json) WITH ORDINALITY ORDER BY ordinality",
            new { json }).ConfigureAwait(false);
    }

    /// <summary>
    /// Stocul ținut de <see cref="HoldStockAsync"/>. Blocarea e pe sesiune, deci se dă drumul
    /// explicit: o conexiune închisă se întoarce în pool și ar ține-o mai departe.
    /// </summary>
    private sealed class StockHold(NpgsqlConnection connection, object key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await connection.ExecuteAsync("SELECT pg_advisory_unlock(@space, @key)", key).ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Refuzul din <see cref="RefuseInsertsAsync"/>; la sfârșit, baza primește iar orice rând.</summary>
    private sealed class Refusal(TestDatabase database) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await database.ExecuteAsync("DROP FUNCTION test_refused() CASCADE").ConfigureAwait(false);
    }

    private async Task CreateIfMissingAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var name = builder.Database ?? throw new InvalidOperationException("Șirul de conexiune nu are o bază de date.");
        builder.Database = "postgres";
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        if (await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM pg_database WHERE datname = @name", new { name }).ConfigureAwait(false) == 0)
        {
            await connection.ExecuteAsync($"CREATE DATABASE \"{name}\"").ConfigureAwait(false);
        }
        // orele scrise ca text în teste (și în datele fixe) sunt ora României, ca din ERP;
        // aplicația nu depinde de asta: ea trimite mereu momente
        await connection.ExecuteAsync($"ALTER DATABASE \"{name}\" SET timezone TO 'Europe/Bucharest'").ConfigureAwait(false);
    }
}

/// <summary>Testele pe baza de date rulează una după alta, pe aceeași bază.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseTests : ICollectionFixture<TestDatabase>
{
    public const string Name = "Baza de test";
}
