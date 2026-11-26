using System.Diagnostics;
using System.Text;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Accounts;
using Logistics.Infrastructure.Containers;
using Logistics.Infrastructure.Fleet;
using Logistics.Infrastructure.History;
using Logistics.Infrastructure.Inbound;
using Logistics.Infrastructure.Keys;
using Logistics.Infrastructure.Labels;
using Logistics.Infrastructure.Loading;
using Logistics.Infrastructure.LoadPlans;
using Logistics.Infrastructure.Orders;
using Logistics.Infrastructure.Planning;
using Logistics.Infrastructure.Settings;
using Logistics.Infrastructure.Shipping;
using Logistics.Infrastructure.Warehouse;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Baza instalării în EF Core: toate tabelele. Fiecare are clasa ei în infrastructură, în
/// folderul funcției, într-un fișier al ei: rândul (<c>...Row</c>), cu maparea alături (clasa
/// <c>Table</c> din el) și cu trecerea din obiectul din domeniu (<c>From</c>) și înapoi
/// (<c>To...</c>). Clasele din domeniu nu se mapează niciodată direct. Conturile sunt chiar
/// clasele lor (<see cref="User"/>, <see cref="UserLogin"/>, tot cu <c>Table</c>), iar cheile
/// Data Protection sunt ale ASP.NET (<see cref="DataProtectionKeyTable"/>).
/// </summary>
/// <remarks>
/// <para>
/// Numele tabelelor le dă maparea; coloanele au numele proprietăților cu litere mici și
/// <c>_</c> (<c>ReceivedAt</c> → <c>received_at</c>); cheile și indexurile, numele date de EF Core.
/// </para>
/// <para>
/// Orele sunt momente: în bază, data și ora în UTC (tipul pe care îl are orice server); în
/// aplicație, <see cref="DateTimeOffset"/> în ora României. Zilele sunt <see cref="DateOnly"/>,
/// documentele (pachetele unei comenzi, setările, detaliile din istoric) sunt text json.
/// </para>
/// <para>
/// Un context e al unei cereri (scoped): repository-urile din cerere lucrează pe el, iar unitatea
/// de lucru (<see cref="UnitOfWork"/>) e tranzacția lui. Interogările nu urmăresc rândurile
/// citite (cine vrea să schimbe un rând citit cere <c>AsTracking()</c>), iar după fiecare salvare
/// contextul uită ce a urmărit.
/// </para>
/// </remarks>
internal sealed class LogisticsDbContext(DbContextOptions<LogisticsDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Ce se poate urmări din afară (OpenTelemetry, testele): o activitate „Hold” cât o tranzacție
    /// cere și așteaptă o blocare (<see cref="HoldAsync"/>), cu numele ei în <see cref="HoldTag"/>.
    /// </summary>
    public static readonly ActivitySource Diagnostics = new(DiagnosticsName);

    public const string DiagnosticsName = "Logistics.Database";

    public const string HoldTag = "lock.name";

    public DbSet<User> Users => Set<User>();

    public DbSet<UserLogin> UserLogins => Set<UserLogin>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<SecretRow> Secrets => Set<SecretRow>();

    public DbSet<SettingRow> Settings => Set<SettingRow>();

    public DbSet<VehicleRow> Vehicles => Set<VehicleRow>();

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    public DbSet<OrderMoveRow> OrderMoves => Set<OrderMoveRow>();

    public DbSet<PlanRow> Plans => Set<PlanRow>();

    public DbSet<PlanItemRow> PlanItems => Set<PlanItemRow>();

    public DbSet<RoadDistanceRow> RoadDistances => Set<RoadDistanceRow>();

    public DbSet<RoadRouteRow> RoadRoutes => Set<RoadRouteRow>();

    public DbSet<LabelOverrideRow> LabelOverrides => Set<LabelOverrideRow>();

    public DbSet<HistoryRow> History => Set<HistoryRow>();

    public DbSet<ShipmentRow> Shipments => Set<ShipmentRow>();

    public DbSet<ShipmentEventRow> ShipmentEvents => Set<ShipmentEventRow>();

    public DbSet<LoadRow> Loads => Set<LoadRow>();

    public DbSet<ContainerRow> Containers => Set<ContainerRow>();

    public DbSet<ContainerEventRow> ContainerEvents => Set<ContainerEventRow>();

    public DbSet<LoadPlanRow> LoadPlans => Set<LoadPlanRow>();

    public DbSet<ArrivalRow> Arrivals => Set<ArrivalRow>();

    public DbSet<ArrivalLineRow> ArrivalLines => Set<ArrivalLineRow>();

    public DbSet<LocationRow> Locations => Set<LocationRow>();

    public DbSet<LayoutRow> Layouts => Set<LayoutRow>();

    public DbSet<StockCountRow> StockCounts => Set<StockCountRow>();

    public DbSet<StockCountLocationRow> StockCountLocations => Set<StockCountLocationRow>();

    public DbSet<StockCountLineRow> StockCountLines => Set<StockCountLineRow>();

    public DbSet<ProductSheetRow> ProductSheets => Set<ProductSheetRow>();

    public DbSet<StockRow> Stock => Set<StockRow>();

    public DbSet<StockMoveRow> StockMoves => Set<StockMoveRow>();

    public DbSet<PickRow> Picks => Set<PickRow>();

    public DbSet<PickLineRow> PickLines => Set<PickLineRow>();

    public DbSet<LockRow> Locks => Set<LockRow>();

    /// <summary>
    /// Salvează și uită rândurile urmărite, și după o salvare reușită, și după una refuzată: fiecare
    /// salvare e completă, iar următorul repository din cerere pornește de la un context curat.
    /// </summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        finally
        {
            ChangeTracker.Clear();
        }
    }

    /// <inheritdoc cref="SaveChanges(bool)"/>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Scrie tot sau nimic, în mai mulți pași (rânduri adăugate sau schimbate, comenzi
    /// <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>): într-o tranzacție a ei sau, într-o unitate de
    /// lucru (<see cref="UnitOfWork"/>), în tranzacția unității, salvată odată cu ea.
    /// </summary>
    public async Task<T> WriteAsync<T>(Func<Task<T>> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        if (Database.CurrentTransaction is not null)
        {
            var written = await write().ConfigureAwait(false);
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return written;
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await write().ConfigureAwait(false);
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return result;
        }
        catch
        {
            ChangeTracker.Clear(); // ce n-a apucat să se salveze nu se mai salvează
            throw;
        }
    }

    /// <inheritdoc cref="WriteAsync{T}"/>
    public Task WriteAsync(Func<Task> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);

        return WriteAsync(
            async () =>
            {
                await write().ConfigureAwait(false);

                return true;
            },
            cancellationToken);
    }

    /// <summary>
    /// Ține pe loc numele date (câte un rând din tabela locks, <see cref="LockRow"/>) până la
    /// sfârșitul tranzacției în curs: altă tranzacție care cere un nume ținut stă la rând. Numele se
    /// iau mereu în aceeași ordine, ca două tranzacții să nu se aștepte una pe alta.
    /// </summary>
    /// <remarks>
    /// Un nume cerut prima dată își face rândul, în tranzacția asta: până la commit e doar al ei.
    /// Dacă altă tranzacție îl face în același timp, a doua așteaptă după prima (cheia e unică),
    /// apoi îl ține ca pe unul vechi. Un nume cunoscut se ține dintr-o singură comandă.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Fără o tranzacție în curs, blocarea s-ar termina imediat.</exception>
    public async Task HoldAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Se ține pe loc doar într-o tranzacție (o unitate de lucru): în afara ei, blocarea s-ar termina imediat.");
        }

        foreach (var name in names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            using (Diagnostics.StartActivity("Hold", ActivityKind.Internal, default(ActivityContext), [new(HoldTag, name)])) // cât stă la rând
            {
                if (await HoldRowAsync(name, cancellationToken).ConfigureAwait(false) > 0)
                {
                    continue;
                }

                // un nume cerut prima dată: rândul lui, nou, e al tranzacției până la commit
                Locks.Add(new LockRow { Name = name });
                try
                {
                    await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (DbUpdateException)
                {
                    // l-a făcut altă tranzacție între timp: după ea, rândul e de ținut
                    await HoldRowAsync(name, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    /// <summary>
    /// Pune rândul cu cheia lui și salvează: îl adaugă dacă nu e în bază, altfel îi scrie valorile.
    /// Dacă altcineva l-a adăugat între timp (cheia e deja luată), îl aduce la zi pe al lui.
    /// </summary>
    public async Task AddOrUpdateAsync<TRow>(TRow row, CancellationToken cancellationToken = default)
        where TRow : class
    {
        var stored = await Entry(row).GetDatabaseValuesAsync(cancellationToken).ConfigureAwait(false);
        Entry(row).State = stored is null ? EntityState.Added : EntityState.Modified;
        try
        {
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException) when (stored is null)
        {
            Entry(row).State = EntityState.Modified;
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Ține rândul blocării, dacă există: câte rânduri a schimbat (0 sau 1).</summary>
    private Task<int> HoldRowAsync(string name, CancellationToken cancellationToken) =>
        Locks.Where(hold => hold.Name == name).ExecuteUpdateAsync(set => set.SetProperty(hold => hold.Holds, hold => hold.Holds + 1), cancellationToken);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<MomentConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LogisticsDbContext).Assembly);
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            property.SetColumnName(ColumnName(property.Name));
        }
    }

    /// <summary>Numele coloanei unei proprietăți: <c>ReceivedAt</c> → <c>received_at</c>, <c>VolumeM3</c> → <c>volume_m3</c>.</summary>
    internal static string ColumnName(string property)
    {
        var name = new StringBuilder(property.Length + 4);
        for (var i = 0; i < property.Length; i++)
        {
            var letter = property[i];
            if (char.IsUpper(letter) && i > 0 && (char.IsLower(property[i - 1]) || char.IsDigit(property[i - 1])))
            {
                name.Append('_');
            }
            name.Append(char.ToLowerInvariant(letter));
        }

        return name.ToString();
    }

    /// <summary>Un moment: în bază, data și ora în UTC; citit înapoi în ora României (<see cref="RomanianClock"/>).</summary>
    private sealed class MomentConverter() : ValueConverter<DateTimeOffset, DateTime>(
        moment => moment.UtcDateTime,
        utc => RomanianClock.Of(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc))));
}
