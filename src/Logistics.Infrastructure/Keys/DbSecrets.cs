using System.Security.Cryptography;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;

namespace Logistics.Infrastructure.Keys;

/// <summary>
/// Secretele firmei (cheile API ale transportatorilor, tokenul webhook-ului), câte un rând în
/// tabela <c>secrets</c>, protejate cu Data Protection. Fiecare e legat de numele lui: valoarea
/// unui secret mutată la altul nu se poate citi. Nu ajung niciodată în paginile sau în API-ul
/// aplicației.
/// </summary>
/// <remarks>
/// Un secret care nu se mai poate citi (cheile Data Protection s-au schimbat, de exemplu cu alt
/// certificat) e ca lipsă: trebuie pus din nou din Setări.
/// </remarks>
internal sealed partial class DbSecrets(Database database, IDataProtectionProvider protection, ILogger<DbSecrets> logger) : ISecrets
{
    private const string Purpose = "Logistics.Secrets";

    public async Task<string?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var stored = await db.ValueAsync<string>("SELECT value FROM secrets WHERE name = @name", new { name }).ConfigureAwait(false);
        if (stored is null)
        {
            return null;
        }

        try
        {
            return Protector(name).Unprotect(stored);
        }
        catch (CryptographicException exception)
        {
            Unreadable(logger, name, exception);

            return null;
        }
    }

    public async Task SetAsync(string name, string? value, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(value))
        {
            await db.ExecuteAsync("DELETE FROM secrets WHERE name = @name", new { name }).ConfigureAwait(false);

            return;
        }

        await db.ExecuteAsync(
            "INSERT INTO secrets (name, value) VALUES (@name, @value) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name, value = Protector(name).Protect(value) }).ConfigureAwait(false);
    }

    private IDataProtector Protector(string name) => protection.CreateProtector(Purpose, name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Secretul {Name} nu se poate citi (s-au schimbat cheile aplicației?): trebuie pus din nou din Setări.")]
    private static partial void Unreadable(ILogger logger, string name, Exception exception);
}
