<?php

namespace Tms\Loading;

use DateTimeImmutable;

/** O încărcătură încărcată: din planul cărei zile, ce (mașina, transportatorul), cât, când și cine. */
final readonly class Loaded
{
    public function __construct(
        public string $planDate,
        public string $key,
        public string $title,
        public int $orders,
        public int $parcels,
        public DateTimeImmutable $at,
        public string $by,
    ) {
    }
}
