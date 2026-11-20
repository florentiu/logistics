<?php

namespace Tms\Warehouse;

use DateTimeImmutable;

/**
 * O mișcare de stoc, așa cum rămâne în registru: când, ce, cât, de unde (null = din
 * afara depozitului), unde (null = iese din depozit), pentru ce (avizul, comanda) și cine.
 */
final readonly class StockMove
{
    public function __construct(
        public DateTimeImmutable $at,
        public MoveKind $kind,
        public string $productCode,
        public string $productName,
        public string $unit,
        public float $quantity,
        public ?string $from,
        public ?string $to,
        public string $reference,
        public string $userName,
    ) {
    }
}
