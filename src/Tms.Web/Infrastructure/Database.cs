using Npgsql;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Baza de date a instalației (PostgreSQL): una singură, a firmei care folosește aplicația.
/// Fiecare operație a unui repository deschide o sesiune pe o conexiune din pool. Ce trebuie
/// scris împreună (planul confirmat, o mișcare de stoc) se scrie într-o tranzacție.
/// </summary>
public sealed class Database(NpgsqlDataSource source)
{
    /// <summary>O sesiune fără tranzacție: fiecare comandă se salvează imediat.</summary>
    public async Task<DbSession> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = await source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        return new DbSession(connection, null, cancellationToken);
    }

    /// <summary>
    /// O sesiune într-o tranzacție: se salvează doar la <see cref="DbSession.CommitAsync"/>;
    /// altfel (o excepție, un return devreme) se anulează tot.
    /// </summary>
    public async Task<DbSession> BeginAsync(CancellationToken cancellationToken = default)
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
}
