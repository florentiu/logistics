using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Schema bazei: aplică, în ordine, migrările EF Core din <c>Data/Migrations</c> care nu s-au
/// aplicat încă. EF Core le ține minte în tabela <c>__EFMigrationsHistory</c>. O schimbare a
/// tabelelor (în rânduri sau în mapare) se face cu o migrare nouă:
/// <c>dotnet ef migrations add NumeleSchimbării --project src/Logistics.Infrastructure --output-dir Data/Migrations</c>.
/// </summary>
/// <remarks>
/// Se pornește cu <c>dotnet Logistics.Web.dll migrate</c>, la instalare și la fiecare versiune
/// nouă. O bază care lipsește se creează. Sunt refuzate, fără să se atingă ceva în ele: o bază cu
/// tabele, dar fără migrările aplicației (de exemplu cu schema veche, făcută de scripturile SQL),
/// și una cu migrări pe care aplicația nu le are (a unei versiuni mai noi).
/// </remarks>
public sealed partial class Migrator
{
    private readonly LogisticsDbContext context;
    private readonly ILogger<Migrator> logger;

    internal Migrator(LogisticsDbContext context, ILogger<Migrator> logger) => (this.context, this.logger) = (context, logger);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await RefuseForeignSchemaAsync(context, cancellationToken).ConfigureAwait(false);

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        Migrated(logger, pending.Count > 0 ? string.Join(", ", pending) : "niciuna");
    }

    private static async Task RefuseForeignSchemaAsync(LogisticsDbContext context, CancellationToken cancellationToken)
    {
        var creator = context.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return; // o bază nouă: o face MigrateAsync
        }

        var applied = (await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        if (applied.Count == 0)
        {
            if (await creator.HasTablesAsync(cancellationToken).ConfigureAwait(false))
            {
                throw new InvalidOperationException(
                    "Baza are deja tabele, dar nicio migrare a aplicației (de exemplu schema veche, făcută de scripturile SQL). Pune aplicația pe o bază nouă, goală, și rulează din nou migrate.");
            }

            return; // o bază goală
        }

        var known = context.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
        var unknown = applied.Where(name => !known.Contains(name)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                $"Baza are migrări pe care aplicația nu le cunoaște ({string.Join(", ", unknown)}): e a unei versiuni mai noi. Pornește versiunea aceea sau pune aplicația pe o bază nouă.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Schema bazei e la zi. Migrări aplicate acum: {Names}.")]
    private static partial void Migrated(ILogger logger, string names);
}
