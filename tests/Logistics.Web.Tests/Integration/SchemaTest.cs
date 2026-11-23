using System.Data.Common;
using Logistics.Infrastructure.Accounts;
using Logistics.Infrastructure.Data;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logistics.Web.Tests.Integration;

/// <summary>
/// Schema făcută de <c>migrate</c> (toate migrările din <c>Infrastructure/Data/Migrations</c>, peste
/// o bază nouă, ca la o instalare nouă) și tabelele ei, cum le vede EF Core.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class SchemaTest(TestDatabase database)
{
    private static readonly string[] UserColumns =
    [
        "id", "name", "email", "normalized_email", "role", "security_stamp", "created_at", "updated_at",
    ];

    [Fact]
    public async Task TheDatabaseHasEveryMigrationAndTheTablesMatchTheModel()
    {
        await using var context = await database.Contexts.CreateDbContextAsync(TestContext.Current.CancellationToken);

        Assert.Equal(context.Database.GetMigrations(), await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        // o schimbare a tabelelor fără migrarea ei: dotnet ef migrations add ...
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task UsersHaveTheColumnsForLocalSsoProfiles()
    {
        await using var context = await database.Contexts.CreateDbContextAsync(TestContext.Current.CancellationToken);
        var users = context.Model.FindEntityType(typeof(User))!;

        Assert.Equal(UserColumns.Order(StringComparer.Ordinal), users.GetProperties().Select(property => property.GetColumnName()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TimesAreMomentsDaysAreDatesAndDocumentsAreText()
    {
        await using var context = await database.Contexts.CreateDbContextAsync(TestContext.Current.CancellationToken);
        var columns = context.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties().Select(property => (Table: entity.GetTableName()!, Property: property))).ToList();

        // orele: momente, păstrate ca dată și oră UTC, pe orice server
        var moments = columns.Where(column => column.Property.ClrType.IsAssignableTo(typeof(DateTimeOffset?))).ToList();
        Assert.True(moments.Count > 20);
        Assert.All(moments, column => Assert.Equal(typeof(DateTime), column.Property.GetTypeMapping().Converter?.ProviderClrType));
        // zilele: ziua planului (și a rândurilor lui), a încărcării, a expedierii
        Assert.Equal(4, columns.Count(column => column.Property.ClrType == typeof(DateOnly)));

        string[] documents = ["history.details", "label_overrides.fields", "orders.lines", "orders.packages", "road_routes.geometry", "settings.value"];
        Assert.All(
            columns.Where(column => documents.Contains($"{column.Table}.{column.Property.GetColumnName()}")),
            column => Assert.Equal((typeof(string), (int?)null), (column.Property.ClrType, column.Property.GetMaxLength())));
    }

    [Fact]
    public async Task ADatabaseWithAnOlderSchemaIsRefusedUntouched()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connection = new DbConnectionStringBuilder { ConnectionString = TestDatabase.ConnectionString };
        connection["Database"] = "logistics_old_schema_test";
        await using (var old = new OldSchema(connection.ConnectionString))
        {
            // ca o bază făcută de scripturile SQL de dinainte (DbUp): doar jurnalul lor
            await old.Database.EnsureDeletedAsync(cancellationToken);
            await old.Database.EnsureCreatedAsync(cancellationToken);
            old.Add(new OldSchema.Script { ScriptName = "0001_logistics_schema.sql" });
            await old.SaveChangesAsync(cancellationToken);
        }

        var contexts = new Contexts(connection.ConnectionString);
        await using (var target = contexts.CreateDbContext())
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new Migrator(target, NullLogger<Migrator>.Instance).RunAsync(cancellationToken));
            Assert.Contains("schema veche", error.Message, StringComparison.Ordinal);
        }

        await using var check = contexts.CreateDbContext();
        Assert.Empty(await check.Database.GetAppliedMigrationsAsync(cancellationToken));
        await Assert.ThrowsAnyAsync<DbException>(() => check.Users.AnyAsync(cancellationToken)); // tabelele aplicației nu s-au făcut
        await check.Database.EnsureDeletedAsync(cancellationToken);
    }

    /// <summary>Contextele aplicației pe altă bază decât cea de test.</summary>
    private sealed class Contexts(string connectionString) : IDbContextFactory<LogisticsDbContext>
    {
        public LogisticsDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<LogisticsDbContext>();
            DatabaseServer.Use(options, connectionString);

            return new LogisticsDbContext(options.Options);
        }
    }

    /// <summary>O bază cu doar jurnalul scripturilor SQL de dinainte (tabela schemaversions).</summary>
    private sealed class OldSchema(string connectionString) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => DatabaseServer.Use(optionsBuilder, connectionString);

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Script>().ToTable("schemaversions");

        public sealed class Script
        {
            public int Id { get; set; }

            public required string ScriptName { get; set; }
        }
    }
}
