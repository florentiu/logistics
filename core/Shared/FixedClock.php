<?php

namespace Tms\Shared;

use DateTimeImmutable;

/** Ceas oprit la o oră dată (pentru teste și pentru zilele demo din trecut). */
final class FixedClock implements Clock
{
    public function __construct(private readonly DateTimeImmutable $now)
    {
    }

    public function now(): DateTimeImmutable
    {
        return $this->now;
    }
}
