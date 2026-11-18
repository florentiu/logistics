<?php

namespace Tms\Labels;

use Tms\Orders\Package;

/**
 * Ce e în colet. Dimensiunile și greutatea vin din comandă; produsul nu îl știm
 * încă (vine din ERP), așa că până atunci se scrie de mână. Se poate corecta.
 */
final readonly class Content
{
    use Correctable;

    /** @param int|float|string $kg automat din comandă; corectat, ce s-a scris („9,5”) */
    public function __construct(
        public string $name,
        public string $qty,
        public string $unit,
        public string $dims,
        public int|float|string $kg,
    ) {
    }

    public static function of(Package $package): self
    {
        return new self('', '', '', "{$package->l} × {$package->w} × {$package->h} cm", $package->kg);
    }

    /** @return array{name: string, qty: string, unit: string, dims: string, kg: int|float|string} */
    public function toArray(): array
    {
        return ['name' => $this->name, 'qty' => $this->qty, 'unit' => $this->unit, 'dims' => $this->dims, 'kg' => $this->kg];
    }
}
