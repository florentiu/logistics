using Logistics.Domain.Shared;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Unitatea de lucru a cererii (<see cref="IUnitOfWork"/>): tranzacția contextului ei
/// (<see cref="LogisticsDbContext"/>). Toate repository-urile din cerere lucrează pe același
/// context, deci tot ce scriu cât rulează unitatea se salvează împreună, la sfârșit.
/// </summary>
/// <remarks>
/// O unitate pornită în alta e un savepoint în tranzacția celei mari: dacă eșuează, se anulează
/// doar ce a scris ea, iar cea mare merge mai departe (cine a pornit-o poate prinde excepția),
/// și după o eroare a bazei, și după o cerere oprită.
/// </remarks>
internal sealed class UnitOfWork(LogisticsDbContext context) : IUnitOfWork
{
    /// <summary>Câte unități sunt în curs, una în alta (numele savepoint-urilor).</summary>
    private int depth;

    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (context.Database.CurrentTransaction is { } outer)
        {
            return await RunInsideAsync(outer, work, cancellationToken).ConfigureAwait(false);
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await work().ConfigureAwait(false);
            // odată hotărât, commit-ul merge până la capăt, chiar dacă cererea s-a oprit între timp
            // (altfel n-ai ști dacă s-a salvat)
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);

            return result;
        }
        catch
        {
            context.ChangeTracker.Clear(); // ce n-a apucat să se salveze nu se mai salvează
            throw;
        }
    }

    private async Task<T> RunInsideAsync<T>(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction outer, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        var savepoint = $"unit_{++depth}";
        try
        {
            await outer.CreateSavepointAsync(savepoint, cancellationToken).ConfigureAwait(false);
            try
            {
                var result = await work().ConfigureAwait(false);
                await outer.ReleaseSavepointAsync(savepoint, cancellationToken).ConfigureAwait(false);

                return result;
            }
            catch
            {
                context.ChangeTracker.Clear();
                await outer.RollbackToSavepointAsync(savepoint, CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            depth--;
        }
    }
}
