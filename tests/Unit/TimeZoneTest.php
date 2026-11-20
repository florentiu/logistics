<?php

use Tests\TestCase;
use Tms\Shared\SystemClock;

/**
 * Aplicația merge pe ora României: ceasul, ce se scrie în bază (ora locală) și ce
 * pleacă spre browser (cu decalajul zilei: +02:00 iarna, +03:00 vara).
 *
 * @internal
 */
final class TimeZoneTest extends TestCase
{
    public function testTheAppRunsOnRomanianTime(): void
    {
        $this->assertSame('Europe/Bucharest', config('app.timezone'));
        $this->assertSame('Europe/Bucharest', date_default_timezone_get());
        $this->assertSame('Europe/Bucharest', (new SystemClock())->now()->getTimezone()->getName());
    }

    public function testTheBrowserGetsTheOffsetOfTheDay(): void
    {
        $this->assertSame('2026-11-20T18:30:00+02:00', (new DateTimeImmutable('2026-11-20 18:30'))->format(DATE_ATOM));
        $this->assertSame('2026-07-20T18:30:00+03:00', (new DateTimeImmutable('2026-07-20 18:30'))->format(DATE_ATOM));
    }
}
