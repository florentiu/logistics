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
/// <para>Toate comenzile folosesc tokenul de anulare primit la deschiderea sesiunii.</para>
/// <para>
/// O sesiune deschisă într-o unitate de lucru (<see cref="Database.RunAsync{T}"/>) e a unității:
/// aceeași conexiune și tranzacție. Repository-ul o folosește la fel (<c>await using</c>,
/// <see cref="CommitAsync"/>), dar nu o închide și nu o salvează: le face unitatea, la sfârșit.
/// </para>
/// </remarks>
public sealed class DbSession : IAsyncDisposable
{
    private readonly NpgsqlConnection connection;
    private readonly NpgsqlTransaction? transaction;
    private readonly CancellationToken cancellationToken;

    /// <summary>A ei conexiunea și tranzacția (le închide și le salvează), nu a unității de lucru.</summary>
    private readonly bool owned;

    internal DbSession(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken, bool owned = true)
    {
        this.connection = connection;
        this.transaction = transaction;
        this.cancellationToken = cancellationToken;
        this.owned = owned;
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

    /// <summary>Salvează tranzacția. Într-o unitate de lucru, nu acum: odată cu unitatea.</summary>
    public Task CommitAsync()
    {
        if (!owned)
        {
            return Task.CompletedTask;
        }

        return Transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Închide sesiunea; o tranzacție nesalvată se anulează. Una a unității de lucru rămâne deschisă.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!owned)
        {
            return;
        }
        if (transaction is not null)
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
        await connection.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Sesiunea unității de lucru, pentru un repository din ea (cu tokenul lui de anulare).</summary>
    internal DbSession Join(CancellationToken cancellationToken) => new(connection, transaction, cancellationToken, owned: false);

    /// <summary>
    /// Salvează unitatea de lucru. Nu se mai oprește la anularea cererii: odată hotărât, commit-ul
    /// merge până la capăt (altfel n-ai ști dacă s-a salvat).
    /// </summary>
    internal Task CompleteAsync() => Transaction.CommitAsync(CancellationToken.None);

    /// <summary>Un punct în tranzacție, la care se poate întoarce o unitate din unitate.</summary>
    internal Task SaveAsync(string savepoint, CancellationToken cancellationToken) => Transaction.SaveAsync(savepoint, cancellationToken);

    /// <summary>Ce s-a scris după punct rămâne în tranzacție.</summary>
    internal Task ReleaseAsync(string savepoint, CancellationToken cancellationToken) => Transaction.ReleaseAsync(savepoint, cancellationToken);

    /// <summary>
    /// Anulează ce s-a scris după punct, iar tranzacția merge mai departe: și după o eroare a bazei
    /// (care altfel ar strica toată tranzacția), și după o cerere oprită.
    /// </summary>
    internal Task RollbackAsync(string savepoint) => Transaction.RollbackAsync(savepoint, CancellationToken.None);

    private NpgsqlTransaction Transaction => transaction ?? throw new InvalidOperationException("Sesiunea nu are o tranzacție.");

    private CommandDefinition Command(string sql, object? parameters) =>
        new(sql, parameters, transaction, cancellationToken: cancellationToken);

    // Dapper dă rândurile ca DapperRow, care e un dicționar coloană → valoare
    private static Row ToRow(object row) => new((IReadOnlyDictionary<string, object?>)row);
}
