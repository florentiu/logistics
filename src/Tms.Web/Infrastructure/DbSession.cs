using Dapper;
using Npgsql;
using Tms.Shared;

namespace Tms.Web.Infrastructure;

/// <summary>
/// O conexiune deschisă (și, la nevoie, o tranzacție), cu interogările prin Dapper. Parametrii
/// sunt un obiect anonim (<c>new { number }</c> pentru <c>@number</c>); o listă se trimite ca
/// tablou (<c>string[]</c>) și se folosește cu <c>= ANY(@numbers)</c>.
/// </summary>
/// <remarks>
/// Toate comenzile folosesc tokenul de anulare primit la deschiderea sesiunii.
/// </remarks>
public sealed class DbSession : IAsyncDisposable
{
    private readonly NpgsqlConnection connection;
    private readonly NpgsqlTransaction? transaction;
    private readonly CancellationToken cancellationToken;

    internal DbSession(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        this.connection = connection;
        this.transaction = transaction;
        this.cancellationToken = cancellationToken;
    }

    /// <summary>Rândurile găsite, coloană → valoare, cum le citește domeniul (<c>FromRow</c>).</summary>
    public async Task<IReadOnlyList<Row>> RowsAsync(string sql, object? parameters = null)
    {
        var rows = await connection.QueryAsync(Command(sql, parameters)).ConfigureAwait(false);

        return [.. rows.Select(row => ToRow(row))];
    }

    /// <summary>Primul rând găsit, sau null.</summary>
    public async Task<Row?> RowAsync(string sql, object? parameters = null)
    {
        var row = await connection.QueryFirstOrDefaultAsync(Command(sql, parameters)).ConfigureAwait(false);

        return row is null ? null : ToRow(row);
    }

    /// <summary>Prima coloană a fiecărui rând.</summary>
    public async Task<IReadOnlyList<T>> ValuesAsync<T>(string sql, object? parameters = null) =>
        [.. await connection.QueryAsync<T>(Command(sql, parameters)).ConfigureAwait(false)];

    /// <summary>Prima coloană a primului rând, sau valoarea implicită dacă nu e niciun rând (ori e NULL).</summary>
    public Task<T?> ValueAsync<T>(string sql, object? parameters = null) =>
        connection.ExecuteScalarAsync<T>(Command(sql, parameters));

    /// <summary>Rulează o comandă (INSERT, UPDATE, DELETE); câte rânduri a atins.</summary>
    public Task<int> ExecuteAsync(string sql, object? parameters = null) =>
        connection.ExecuteAsync(Command(sql, parameters));

    /// <summary>Salvează tranzacția.</summary>
    public Task CommitAsync() =>
        transaction?.CommitAsync(cancellationToken) ?? throw new InvalidOperationException("Sesiunea nu are o tranzacție.");

    /// <summary>Închide sesiunea; o tranzacție nesalvată se anulează.</summary>
    public async ValueTask DisposeAsync()
    {
        if (transaction is not null)
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
        await connection.DisposeAsync().ConfigureAwait(false);
    }

    private CommandDefinition Command(string sql, object? parameters) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);

    // Dapper dă rândurile ca DapperRow, care e un dicționar coloană → valoare
    private static Row ToRow(object row) => new((IReadOnlyDictionary<string, object?>)row);
}
