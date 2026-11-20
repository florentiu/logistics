namespace Tms.Shared;

/// <summary>
/// Ceasul aplicației: ora sistemului, pe fusul României (Europe/Bucharest: +02:00 iarna,
/// +03:00 vara). Nucleul primește un <see cref="TimeProvider"/> și citește „acum” cu
/// <see cref="TimeProvider.GetLocalNow"/>. În aplicație e acesta; în teste, un
/// FakeTimeProvider cu același fus.
/// </summary>
/// <remarks>
/// Nucleul nu citește niciodată direct <c>DateTime.Now</c>, <c>DateTimeOffset.UtcNow</c>
/// sau <c>TimeProvider.System</c> (ArchitectureTest pică): ora vine doar de aici.
/// </remarks>
public sealed class RomanianClock : TimeProvider
{
    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest");

    public override TimeZoneInfo LocalTimeZone => TimeZone;

    /// <summary>
    /// Momentul unei ore din România, cu decalajul zilei: 20.11.2026 18:30 → +02:00,
    /// 20.07.2026 18:30 → +03:00. Așa se citesc orele din bază, unde se scriu ca oră locală.
    /// </summary>
    public static DateTimeOffset At(DateTime local)
    {
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        return new DateTimeOffset(time, TimeZone.GetUtcOffset(time));
    }
}
