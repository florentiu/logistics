using System.Globalization;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;

namespace Logistics.Tests.Unit;

/// <summary>
/// Aplicația merge pe ora României: ceasul, ce se scrie în bază (ora locală) și ce pleacă
/// spre browser (cu decalajul zilei: +02:00 iarna, +03:00 vara).
/// </summary>
public sealed class TimeZoneTest
{
    [Fact]
    public void TheAppRunsOnRomanianTime()
    {
        var clock = new RomanianClock();
        var now = clock.GetLocalNow();

        Assert.Equal("Europe/Bucharest", clock.LocalTimeZone.Id);
        Assert.Equal(RomanianClock.TimeZone.GetUtcOffset(now), now.Offset); // oricare ar fi fusul serverului
    }

    [Fact]
    public void TheBrowserGetsTheOffsetOfTheDay()
    {
        Assert.Equal("2026-11-20T18:30:00+02:00", Atom(RomanianClock.At(new DateTime(2026, 11, 20, 18, 30, 0))));
        Assert.Equal("2026-07-20T18:30:00+03:00", Atom(RomanianClock.At(new DateTime(2026, 7, 20, 18, 30, 0))));
    }

    [Fact]
    public void TestsStopTheClockOnRomanianTime()
    {
        var clock = TestClock.At(new DateTime(2026, 3, 28, 23, 30, 0));
        Assert.Equal("2026-03-28T23:30:00+02:00", Atom(clock.GetLocalNow()));

        clock.Advance(TimeSpan.FromDays(1)); // peste trecerea la ora de vară
        Assert.Equal("2026-03-30T00:30:00+03:00", Atom(clock.GetLocalNow()));
    }

    private static string Atom(DateTimeOffset moment) =>
        moment.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
}
