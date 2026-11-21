using System.Net;
using System.Threading.RateLimiting;

namespace Logistics.Web.Accounts;

/// <summary>
/// Câte încercări de intrare se pot face pe minut pentru același email de la aceeași adresă
/// (<see cref="PartitionedRateLimiter{TResource}"/>, fereastră fixă). Pe email și adresă, nu doar
/// pe adresă: oamenii unui depozit ies spre internet prin aceeași adresă (sau, în spatele unui
/// proxy, prin adresa lui), iar o limită pe adresă i-ar bloca pe toți odată.
/// </summary>
public sealed class LoginLimiter : IDisposable
{
    /// <summary>Peste blocarea contului după 5 parole greșite (Identity), cât să se vadă și mesajul ei.</summary>
    public const int AttemptsPerMinute = 10;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerMinute, Window = Window, QueueLimit = 0 }));

    /// <summary>Null dacă se poate încerca; altfel, după cât timp.</summary>
    public TimeSpan? Attempt(string email, IPAddress? address)
    {
        using var lease = limiter.AttemptAcquire($"{email.Trim().ToUpperInvariant()}|{address}");

        return lease.IsAcquired ? null : lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : Window;
    }

    public void Dispose() => limiter.Dispose();
}
