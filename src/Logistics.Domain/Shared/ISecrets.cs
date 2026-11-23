namespace Logistics.Domain.Shared;

/// <summary>
/// Secretele firmei (chei API, tokenuri): se păstrează criptate, separat de setări, și nu
/// se trimit niciodată înapoi în pagini.
/// </summary>
public interface ISecrets
{
    Task<string?> GetAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>null șterge secretul.</summary>
    Task SetAsync(string name, string? value, CancellationToken cancellationToken = default);
}
