using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Tms.Shared;

namespace Tms.Web.Infrastructure.Keys;

/// <summary>
/// Secretele firmei (cheile API ale transportatorilor, tokenul webhook-ului), criptate, în
/// tabela settings sub numele „secrets”, ca în Laravel: <c>{"data": "..."}</c>. Nu ajung
/// niciodată în paginile sau în API-ul aplicației.
/// </summary>
/// <remarks>
/// Dacă nu se pot citi (cheia aplicației s-a schimbat, sau sunt criptate de Laravel), sunt ca
/// lipsă: trebuie puse din nou din Setări. Așa făcea și Laravel la o cheie schimbată.
/// </remarks>
public sealed partial class DbSecrets(Database database, IDataProtectionProvider protection, ILogger<DbSecrets> logger) : ISecrets
{
    private const string Row = "secrets";

    private readonly IDataProtector protector = protection.CreateProtector("Tms.Secrets");

    public async Task<string?> GetAsync(string name, CancellationToken cancellationToken = default) =>
        (await AllAsync(cancellationToken).ConfigureAwait(false)).TryGetValue(name, out var value) && value.Length > 0 ? value : null;

    public async Task SetAsync(string name, string? value, CancellationToken cancellationToken = default)
    {
        var all = new OrderedDictionary<string, string>(await AllAsync(cancellationToken).ConfigureAwait(false));
        if (string.IsNullOrEmpty(value))
        {
            all.Remove(name);
        }
        else
        {
            all[name] = value;
        }

        var data = protector.Protect(new JsonObject(all.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value))).ToJsonString());
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO settings (name, value) VALUES (@name, @value) ON CONFLICT (name) DO UPDATE SET value = EXCLUDED.value",
            new { name = Row, value = new JsonObject { ["data"] = data }.ToJsonString() }).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<string, string>> AllAsync(CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var stored = await db.ValueAsync<string>("SELECT value FROM settings WHERE name = @name", new { name = Row }).ConfigureAwait(false);

        var found = new OrderedDictionary<string, string>();
        try
        {
            if (stored is not null && JsonNode.Parse(stored)?["data"]?.GetValue<string>() is { } data
                && JsonNode.Parse(protector.Unprotect(data)) is JsonObject secrets)
            {
                foreach (var (name, value) in secrets)
                {
                    if (value?.GetValueKind() == JsonValueKind.String)
                    {
                        found[name] = value.GetValue<string>();
                    }
                }
            }
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or InvalidOperationException or FormatException)
        {
            Unreadable(logger, exception);
        }

        return found;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Secretele nu se pot citi (cheia aplicației s-a schimbat?): trebuie puse din nou din Setări.")]
    private static partial void Unreadable(ILogger logger, Exception exception);
}
