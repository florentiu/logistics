using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Fleet;
using Logistics.Infrastructure.Orders;
using Logistics.Infrastructure.Warehouse;
using Logistics.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Baza de test (<c>logistics_dotnet_test</c>, sau cea din <c>LOGISTICS_TEST_DATABASE</c>), pe
/// serverul aplicației (<see cref="DatabaseServer"/>). La pornire se face din nou, de la zero, cu
/// migrările (<see cref="Migrator"/>). Înaintea fiecărui test, <see cref="ResetAsync"/> golește
/// tabelele. Testele citesc și scriu rândurile prin EF Core (<see cref="QueryAsync{T}"/>,
/// <see cref="RowsAsync{T}"/>, <see cref="ChangeAsync"/>), fără SQL: merg pe orice server.
/// </summary>
/// <remarks>
/// Id-urile date de bază nu mai pornesc de la 1 după golire (nu există un mod standard): testele
/// le iau din rândurile salvate, nu le presupun.
/// </remarks>
public sealed class TestDatabase : IAsyncLifetime
{
    private const string Local = "Host=127.0.0.1;Port=5434;Database=logistics_dotnet_test;Username=logistics;Password=logistics-local";

    /// <summary>Rândurile ca JSON: proprietățile cu <c>_</c> (ca în tabele), orele în ora României, zilele ca <c>yyyy-MM-dd</c>.</summary>
    private static readonly JsonSerializerOptions Rows = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new MomentText(), new DayText() },
    };

    private static readonly JsonSerializerOptions Fixtures = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>Șirul de conexiune la baza de test (și pentru aplicația pornită în teste, <see cref="TestApp"/>).</summary>
    public static string ConnectionString { get; } = Environment.GetEnvironmentVariable("LOGISTICS_TEST_DATABASE") ?? Local;

    /// <summary>
    /// Ce văd testele din salvările și comenzile bazei, și în aplicațiile pornite în teste
    /// (<see cref="TestApp"/>): refuzuri, întâlniri, blocarea stocului.
    /// </summary>
    internal static TestInterceptors Interceptors { get; } = new();

    /// <summary>Ce văd testele pe baza asta: aceleași ca în aplicațiile pornite în teste.</summary>
    private readonly TestInterceptors interceptors = Interceptors;

    private LogisticsDbContext? context;

    /// <summary>Contextele bazei de test, cu <see cref="Interceptors"/>.</summary>
    internal IDbContextFactory<LogisticsDbContext> Contexts { get; } = new TestContexts(ConnectionString);

    /// <summary>
    /// Contextul testului, ca al unei cereri: repository-urile și unitatea de lucru făcute de test
    /// lucrează pe el. Fiecare test (<see cref="ResetAsync"/>) are unul nou.
    /// </summary>
    internal LogisticsDbContext Context => context ??= Contexts.CreateDbContext();

    public async ValueTask InitializeAsync()
    {
        await using var fresh = await Contexts.CreateDbContextAsync();
        await fresh.Database.EnsureDeletedAsync();
        await new Migrator(fresh, NullLogger<Migrator>.Instance).RunAsync();
    }

    public async ValueTask DisposeAsync() => await ForgetContextAsync();

    /// <summary>Toate tabelele goale (în afară de jurnalul migrărilor), fără refuzuri sau întâlniri rămase de la alt test.</summary>
    public async Task ResetAsync()
    {
        interceptors.Clear();
        await ForgetContextAsync();
        await using var tables = await Contexts.CreateDbContextAsync();
        // rândurile care țin de altele pleacă odată cu ele (ON DELETE CASCADE)
        foreach (var table in tables.Model.GetEntityTypes().Select(entity => entity.ClrType).Distinct())
        {
            await (Task<int>)typeof(TestDatabase).GetMethod(nameof(DeleteAllAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(table)
                .Invoke(null, [tables])!;
        }
    }

    /// <summary>Datele fixe ale testelor (flota și comenzile, din tests/Support/fixtures), în ordinea din fișiere.</summary>
    public async Task LoadFixtureAsync()
    {
        var vehicles = JsonSerializer.Deserialize<List<VehicleRow>>(await FixtureAsync("fleet"), Fixtures)!;
        var orders = JsonNode.Parse(await FixtureAsync("orders"))!.AsArray().Select(node => Order(node!.AsObject())).ToList();
        await ChangeAsync(context =>
        {
            context.Vehicles.AddRange(vehicles);
            context.Orders.AddRange(orders);

            return Task.CompletedTask;
        });
    }

    /// <summary>Citește din bază, pe un context al lui.</summary>
    internal async Task<T> QueryAsync<T>(Func<LogisticsDbContext, Task<T>> query)
    {
        await using var context = await Contexts.CreateDbContextAsync();

        return await query(context);
    }

    /// <summary>
    /// Scrie direct în bază, pe un context al lui, salvat la sfârșit: rânduri vechi sau stricate, pe
    /// care aplicația nu le-ar scrie, ori date pregătite pentru test. Rândurile citite aici se
    /// schimbă doar cerute cu <c>AsTracking()</c> (sau prin <c>ExecuteUpdateAsync</c>).
    /// </summary>
    internal async Task ChangeAsync(Func<LogisticsDbContext, Task> change)
    {
        await using var context = await Contexts.CreateDbContextAsync();
        await change(context);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Rândurile găsite ca JSON, ușor de citit în teste: proprietățile cu <c>_</c> (<c>OrderNumber</c> →
    /// <c>order_number</c>), orele în ora României ca text <c>yyyy-MM-dd HH:mm:ss</c>, zilele ca
    /// <c>yyyy-MM-dd</c>, numerele ca numere, null ca null.
    /// </summary>
    /// <example><c>await database.RowsAsync(db => db.Picks.OrderBy(p => p.Id).Select(p => new { p.OrderNumber }))</c></example>
    internal async Task<JsonArray> RowsAsync<T>(Func<LogisticsDbContext, IQueryable<T>> query)
    {
        var rows = await QueryAsync(context => query(context).ToListAsync());

        return JsonSerializer.SerializeToNode(rows, Rows)!.AsArray();
    }

    /// <summary>
    /// De acum până la <c>Dispose</c>, salvările (din teste și din aplicațiile pornite în teste)
    /// care adaugă un rând <typeparamref name="TRow"/> pentru care <paramref name="when"/> e adevărat
    /// sunt refuzate, ca de bază (<see cref="DbUpdateException"/>): o cădere la un pas anume, la
    /// mijlocul unui caz de utilizare.
    /// </summary>
    /// <example><c>using var _ = database.RefuseInserts&lt;HistoryRow&gt;(row => row.Action == "pick.done");</c></example>
    internal IDisposable RefuseInserts<TRow>(Func<TRow, bool> when)
        where TRow : class => interceptors.Refuse(when);

    /// <summary>
    /// De acum până la <c>Dispose</c>, o salvare care adaugă un rând <typeparamref name="TRow"/>
    /// așteaptă până ajung să aștepte <paramref name="count"/> astfel de salvări (cel mult 10 secunde),
    /// apoi pornesc toate deodată: două cereri care au citit amândouă înainte să scrie vreuna.
    /// </summary>
    internal IDisposable MeetBeforeInserting<TRow>(int count)
        where TRow : class => interceptors.Meet<TRow>(count);

    /// <summary>
    /// Ține stocul produsului ocupat până la <c>DisposeAsync</c>, ca un alt caz de utilizare care
    /// lucrează pe el (același rând ca <see cref="DbWarehouseRepository.LockAsync"/>): pașii care îl
    /// cer stau la rând. Așa testul hotărăște ordinea, nu norocul.
    /// </summary>
    public async Task<IAsyncDisposable> HoldStockAsync(string productCode)
    {
        var name = DbWarehouseRepository.LockName(productCode);
        await using (var setup = await Contexts.CreateDbContextAsync())
        {
            if (!await setup.Locks.AnyAsync(hold => hold.Name == name))
            {
                setup.Locks.Add(new LockRow { Name = name });
                await setup.SaveChangesAsync();
            }
        }

        var context = await Contexts.CreateDbContextAsync();
        var transaction = await context.Database.BeginTransactionAsync();
        await context.Locks.Where(hold => hold.Name == name).ExecuteUpdateAsync(set => set.SetProperty(hold => hold.Holds, hold => hold.Holds + 1));
        interceptors.StockHolds = 0;

        return new StockHold(context, transaction);
    }

    /// <summary>
    /// Așteaptă până au cerut stocul (<see cref="DbWarehouseRepository.LockAsync"/>), de când e ținut
    /// (<see cref="HoldStockAsync"/>), <paramref name="count"/> pași, cel mult 10 secunde.
    /// </summary>
    public async Task WaitingForStockAsync(int count)
    {
        for (var tries = 0; interceptors.StockHolds < count; tries++)
        {
            if (tries == 500)
            {
                throw new TimeoutException($"Ar fi trebuit să ceară stocul {count} pași; l-au cerut {interceptors.StockHolds}.");
            }
            await Task.Delay(20);
        }
        await Task.Delay(100); // comanda trimisă ajunge la bază și stă la rând
    }

    private async Task ForgetContextAsync()
    {
        if (context is not null)
        {
            await context.DisposeAsync();
            context = null;
        }
    }

    private static Task<int> DeleteAllAsync<TRow>(LogisticsDbContext context)
        where TRow : class => context.Set<TRow>().ExecuteDeleteAsync();

    private static Task<string> FixtureAsync(string name) =>
        File.ReadAllTextAsync(Path.Combine(Repository.Root, "tests", "Support", "fixtures", $"{name}.json"));

    /// <summary>O comandă din datele fixe: ora primirii e ora României (ca din ERP), pachetele și liniile sunt json.</summary>
    private static OrderRow Order(JsonObject row)
    {
        row["received_at"] = RomanianClock.At(DateTime.Parse(row["received_at"]!.GetValue<string>(), CultureInfo.InvariantCulture)).ToString("O", CultureInfo.InvariantCulture);
        row["packages"] = row["packages"]!.ToJsonString();
        row["lines"] = row["lines"]?.ToJsonString();

        return row.Deserialize<OrderRow>(Fixtures)!;
    }

    /// <summary>Stocul ținut de <see cref="HoldStockAsync"/>; la sfârșit, tranzacția se anulează.</summary>
    private sealed class StockHold(LogisticsDbContext context, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await context.DisposeAsync();
        }
    }

    private sealed class TestContexts(string connectionString) : IDbContextFactory<LogisticsDbContext>
    {
        public LogisticsDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<LogisticsDbContext>().UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
            DatabaseServer.Use(options, connectionString);
            Interceptors.AddTo(options);

            return new LogisticsDbContext(options.Options);
        }
    }

    private sealed class MomentText : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(RomanianClock.Of(value).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
    }

    private sealed class DayText : JsonConverter<DateOnly>
    {
        public override DateOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}

/// <summary>Testele pe baza de date rulează una după alta, pe aceeași bază.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseTests : ICollectionFixture<TestDatabase>
{
    public const string Name = "Baza de test";
}
