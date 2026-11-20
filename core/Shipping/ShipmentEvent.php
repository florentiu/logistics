<?php

namespace Tms\Shipping;

use DateTimeImmutable;

/** Un pas din drumul unei expedieri: starea, când și de unde a venit (de mână, din plan, de la transportator). */
final readonly class ShipmentEvent
{
    public const MANUAL  = 'manual';
    public const PLAN    = 'plan';
    public const CARRIER = 'carrier';

    public function __construct(
        public DateTimeImmutable $at,
        public ShipmentStatus $status,
        public string $note = '',
        public string $source = self::MANUAL,
    ) {
    }
}
