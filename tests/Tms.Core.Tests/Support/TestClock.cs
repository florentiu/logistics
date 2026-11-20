using Microsoft.Extensions.Time.Testing;
using Tms.Shared;

namespace Tms.Tests.Support;

/// <summary>
/// Ceasul testelor: oprit la o oră din România (FixedClock și MovableClock din PHP). Se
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
}
