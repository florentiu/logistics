<?php

namespace Tests\Support;

use DateTimeImmutable;
use Tms\Shared\Clock;

/** Ceas pe care testul îl mută (de exemplu peste miezul nopții). */
final class MovableClock implements Clock
{
    public function __construct(private DateTimeImmutable $now)
    {
    }

    public function now(): DateTimeImmutable
    {
        return $this->now;
    }

    public function moveTo(string $when): void
    {
        $this->now = new DateTimeImmutable($when);
    }
}
