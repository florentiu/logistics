<?php

namespace Tms\Warehouse;

/**
 * Un rând al listei de culegere: cât dintr-un produs se ia de pe un raft. Fără raft
 * (location null) e cantitatea care nu are stoc: lipsește. După culegere, cât s-a luat.
 */
final readonly class PickLine
{
    public function __construct(
        public string $sku,
        public string $name,
        public string $unit,
        public float $quantity,
        public ?string $location,
        public ?float $picked = null,
    ) {
    }

    /** Lipsește din stoc (nu are de unde să fie culeasă)? */
    public function isMissing(): bool
    {
        return $this->location === null;
    }

    /** Același rând, cu încă atât de luat (de pe același raft sau tot lipsă). */
    public function plus(float $quantity): self
    {
        return new self($this->sku, $this->name, $this->unit, round($this->quantity + $quantity, 3), $this->location, $this->picked);
    }

    public function withPicked(float $picked): self
    {
        return new self($this->sku, $this->name, $this->unit, $this->quantity, $this->location, $picked);
    }
}
