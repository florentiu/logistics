using System.Net;
using System.Threading.RateLimiting;

namespace Tms.Web.Accounts;

/// <summary>
/// Cel mult 5 încercări de intrare pe minut pentru același email de la aceeași adresă IP
/// (în Laravel: limiterul „login” din Fortify). Se numără toate încercările, și cele reușite.
/// </summary>
public sealed class LoginThrottle : IDisposable
{
    public const int Attempts = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = Attempts, Window = Window, QueueLimit = 0 }));

    /// <summary>Null dacă se poate încerca; altfel, după cât timp.</summary>
    public TimeSpan? Attempt(string email, IPAddress? ip)
    {
        using var lease = limiter.AttemptAcquire($"{email.ToLowerInvariant()}|{ip}");

        return lease.IsAcquired ? null : lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : Window;
    }

    public void Dispose() => limiter.Dispose();
}
