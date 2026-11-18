<?php

namespace Tms\Orders;

/** O cutie sau un palet din comandă: dimensiunile în cm, greutatea în kg. */
final readonly class Package
{
    public function __construct(
        public int $l,
        public int $w,
        public int $h,
        public int|float $kg,
    ) {
    }

    /** @param array{l: int, w: int, h: int, kg: int|float} $package */
    public static function fromArray(array $package): self
    {
        return new self((int) $package['l'], (int) $package['w'], (int) $package['h'], $package['kg']);
    }

    public function volumeCm3(): int
    {
        return $this->l * $this->w * $this->h;
    }

    /** Europalet (120 × 80) sau mai mare. */
    public function isPallet(): bool
    {
        return $this->l >= 120 && $this->w >= 80;
    }

    /** @return array{l: int, w: int, h: int, kg: int|float} */
    public function toArray(): array
    {
        return ['l' => $this->l, 'w' => $this->w, 'h' => $this->h, 'kg' => $this->kg];
    }
}
