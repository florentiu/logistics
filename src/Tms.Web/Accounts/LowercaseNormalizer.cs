using Microsoft.AspNetCore.Identity;

namespace Tms.Web.Accounts;

/// <summary>
/// Emailul ca nume de cont, cu litere mici (în Laravel: <c>lowercase_usernames</c> din
/// Fortify). Identity, implicit, l-ar face cu litere mari.
/// </summary>
public sealed class LowercaseNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name?.ToLowerInvariant();

    public string? NormalizeEmail(string? email) => email?.ToLowerInvariant();
}
