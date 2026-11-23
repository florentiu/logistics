using Logistics.Domain.Shared;
using Microsoft.Extensions.Time.Testing;

namespace Logistics.Tests.Support;

/// <summary>
/// Ceasul testelor: oprit la o oră din România (FakeTimeProvider). Se
/// mută cu <see cref="FakeTimeProvider.Advance"/> sau <see cref="FakeTimeProvider.SetUtcNow"/>.
/// </summary>
public static class TestClock
{
    public static FakeTimeProvider At(DateTime local)
    {
        // FakeTimeProvider vrea ora în UTC; cu alt decalaj, GetLocalNow l-ar aduna de două ori.
        var clock = new FakeTimeProvider(RomanianClock.At(local).ToUniversalTime());
        clock.SetLocalTimeZone(RomanianClock.TimeZone);

        return clock;
    }

    /// <summary>Mută ceasul la o oră din România (de exemplu peste miezul nopții).</summary>
    public static void MoveTo(this FakeTimeProvider clock, DateTime local) =>
        clock.SetUtcNow(RomanianClock.At(local).ToUniversalTime());
}
