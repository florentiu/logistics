<?php

namespace Tms\Planning;

/**
 * Un rând al unui plan confirmat, așa cum a rămas: comanda, coloana pe care pleacă
 * („flota”, transportatorul), mașina și a câta oprire e pe cursa ei (la flotă).
 */
final readonly class PlanItem
{
    public function __construct(
        public string $orderNumber,
        public string $lane,
        public ?string $vehicleId,
        public ?int $stop,
    ) {
    }
}
