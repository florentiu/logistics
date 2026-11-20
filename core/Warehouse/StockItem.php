<?php

namespace Tms\Warehouse;

use DateTimeImmutable;

/** Cât e dintr-un produs într-o locație, de când (ultima intrare sau ieșire). */
final readonly class StockItem
{
    public function __construct(
        public string $location,
        public string $productCode,
        public string $productName,
        public string $unit,
        public float $quantity,
        public DateTimeImmutable $since,
    ) {
    }
}
