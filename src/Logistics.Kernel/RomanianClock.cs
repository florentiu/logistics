namespace Logistics.Kernel;

/// <summary>
/// Ceasul aplicației: ora sistemului, pe fusul României (Europe/Bucharest: +02:00 iarna,
/// +03:00 vara). Logica (Kernel și Domain/ din module) primește un <see cref="TimeProvider"/>
/// și citește „acum” cu <see cref="TimeProvider.GetLocalNow"/>. În aplicație e acesta; în
/// teste, un FakeTimeProvider cu același fus.
/// </summary>
/// <remarks>
/// Logica nu citește niciodată direct <c>DateTime.Now</c>, <c>DateTimeOffset.UtcNow</c>
/// sau <c>TimeProvider.System</c> (ArchitectureTest pică): ora vine doar de aici.
/// </remarks>
public sealed class RomanianClock : TimeProvider
{
    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest");

    public override TimeZoneInfo LocalTimeZone => TimeZone;

    /// <summary>
    /// Momentul unei ore din România, cu decalajul zilei: 20.11.2026 18:30 → +02:00,
    /// 20.07.2026 18:30 → +03:00. Așa se citesc orele locale primite din afară (comenzile din ERP).
    /// </summary>
    public static DateTimeOffset At(DateTime local)
    {
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        return new DateTimeOffset(time, TimeZone.GetUtcOffset(time));
    }

    /// <summary>Același moment, în ora României (cu decalajul zilei).</summary>
    public static DateTimeOffset Of(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, TimeZone);

    /// <summary>
    /// O zi din România ca interval de momente: de la miezul nopții ei (inclusiv) până la miezul
    /// nopții următoare (exclusiv). Ziua schimbării orei are 23 sau 25 de ore.
    /// </summary>
    public static (DateTimeOffset Start, DateTimeOffset End) Day(DateOnly day) =>
        (At(day.ToDateTime(TimeOnly.MinValue)), At(day.AddDays(1).ToDateTime(TimeOnly.MinValue)));
}
