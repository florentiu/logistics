using Logistics.Domain.Shared;
using Npgsql;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Baza de date a instalației (PostgreSQL): una singură, a firmei care folosește aplicația. Dă
/// repository-urilor sesiunile și cazurilor de utilizare unitatea de lucru
/// (<see cref="IUnitOfWork"/>).
/// </summary>
/// <remarks>
/// <para>
/// În afara unei unități de lucru, fiecare operație a unui repository deschide o sesiune pe o
/// conexiune din pool și se salvează imediat. Într-o unitate (<see cref="RunAsync{T}"/>), toate
/// repository-urile, de la orice funcție, primesc sesiunea ei: aceeași conexiune și aceeași
/// tranzacție, salvată abia la sfârșitul unității. Repository-urile nu se schimbă pentru asta.
/// </para>
/// <para>
/// Unitatea în curs ține de firul logic al cazului de utilizare (<see cref="AsyncLocal{T}"/>, ca
/// la <c>TransactionScope</c>), nu de cerere sau de containerul DI: repository-urile pot rămâne
/// singleton, iar o altă cerere, chiar în același timp, are unitatea ei. O unitate pornită în
/// alta e un savepoint în tranzacția celei mari.
/// </para>
/// </remarks>
internal sealed class Database(NpgsqlDataSource source) : IUnitOfWork
{
    /// <summary>Unitatea de lucru în curs pe firul logic care o rulează, sau null.</summary>
    private static readonly AsyncLocal<Unit?> Current = new();

    static Database() => DbMapping.Apply();

    /// <summary>
    /// E în curs o unitate de lucru (pe baza asta)? Ce ține doar până la sfârșitul tranzacției
    /// (blocările) are nevoie de una.
    /// </summary>
    public bool InUnitOfWork => Running() is not null;

    /// <summary>
    /// O sesiune fără tranzacție: fiecare comandă se salvează imediat. Într-o unitate de lucru,
    /// sesiunea unității.
    /// </summary>
    public async Task<DbSession> OpenAsync(CancellationToken cancellationToken = default) =>
        Running() is { } unit
            ? unit.Session.Join(cancellationToken)
            : new DbSession(await source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false), null, cancellationToken);

    /// <summary>
    /// O sesiune într-o tranzacție: se salvează doar la <see cref="DbSession.CommitAsync"/>;
    /// altfel (o excepție, un return devreme) se anulează tot. Într-o unitate de lucru, sesiunea
    /// unității: se salvează odată cu ea.
    /// </summary>
    public async Task<DbSession> BeginAsync(CancellationToken cancellationToken = default) =>
        Running() is { } unit
            ? unit.Session.Join(cancellationToken)
            : await StartAsync(cancellationToken).ConfigureAwait(false);

    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (Running() is { } outer)
        {
            return await RunInsideAsync(outer, work, cancellationToken).ConfigureAwait(false);
        }

        var previous = Current.Value; // null, sau o unitate pe altă bază, care nu e a noastră
        await using var session = await StartAsync(cancellationToken).ConfigureAwait(false);
        Current.Value = new Unit(source, session, Depth: 0);
        try
        {
            var result = await work().ConfigureAwait(false);
            await session.CompleteAsync().ConfigureAwait(false);

            return result;
        }
        finally
        {
            Current.Value = previous;
        }
    }

    /// <summary>
    /// O unitate dintr-o unitate: un savepoint. Dacă eșuează, se anulează doar ce a scris ea, iar
    /// tranzacția celei mari merge mai departe (cine a pornit-o poate prinde excepția).
    /// </summary>
    private static async Task<T> RunInsideAsync<T>(Unit outer, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        var inner = outer with { Depth = outer.Depth + 1 };
        await outer.Session.SaveAsync(inner.Savepoint, cancellationToken).ConfigureAwait(false);
        Current.Value = inner;
        try
        {
            var result = await work().ConfigureAwait(false);
            await outer.Session.ReleaseAsync(inner.Savepoint, cancellationToken).ConfigureAwait(false);

            return result;
        }
        catch
        {
            await outer.Session.RollbackAsync(inner.Savepoint).ConfigureAwait(false);
            throw;
        }
        finally
        {
            Current.Value = outer;
        }
    }

    /// <summary>Unitatea în curs, dacă e pe baza asta (o tranzacție nu trece de la o bază la alta).</summary>
    private Unit? Running() => Current.Value is { } unit && ReferenceEquals(unit.Source, source) ? unit : null;

    private async Task<DbSession> StartAsync(CancellationToken cancellationToken)
    {
        var connection = await source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            return new DbSession(connection, transaction, cancellationToken);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <param name="Source">Baza unității.</param>
    /// <param name="Session">Conexiunea și tranzacția ei.</param>
    /// <param name="Depth">0 pentru unitatea cea mare, 1 pentru una din ea și tot așa.</param>
    private sealed record Unit(NpgsqlDataSource Source, DbSession Session, int Depth)
    {
        public string Savepoint => $"unit_{Depth}";
    }
}
