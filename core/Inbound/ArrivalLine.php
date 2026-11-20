<?php

namespace Tms\Inbound;

use Tms\Shared\Quantity;

/**
 * Un produs de pe aviz: cât a anunțat furnizorul și, după recepție, cât a venit și cât
 * din ce a venit e deteriorat. Diferențele (lipsă, în plus, deteriorat) se calculează.
 */
final readonly class ArrivalLine
{
    public function __construct(
        public string $code,
        public string $name,
        public string $unit,
        public float $expected,
        public ?float $received = null,
        public float $damaged = 0.0,
    ) {
    }

    /** Recepția liniei: cât a venit și cât e deteriorat (din ce a venit). */
    public function withReceipt(float $received, float $damaged): self
    {
        if ($received < 0 || $damaged < 0) {
            throw new InvalidArrivalStep("{$this->name}: cantitățile nu pot fi negative.");
        }
        if ($damaged > $received) {
            throw new InvalidArrivalStep("{$this->name}: deteriorate pot fi cel mult cele primite ({$received}).");
        }

        return new self($this->code, $this->name, $this->unit, $this->expected, $received, $damaged);
    }

    public function missing(): float
    {
        return $this->received === null ? 0.0 : max(0.0, $this->expected - $this->received);
    }

    public function extra(): float
    {
        return $this->received === null ? 0.0 : max(0.0, $this->received - $this->expected);
    }

    public function hasIssue(): bool
    {
        return $this->missing() > 0 || $this->extra() > 0 || $this->damaged > 0;
    }

    /** Diferența, pentru oameni: „lipsă 4 BUC, deteriorat 1 BUC”. */
    public function issue(): string
    {
        $parts = [];
        foreach (['lipsă' => $this->missing(), 'în plus' => $this->extra(), 'deteriorat' => $this->damaged] as $label => $qty) {
            if ($qty > 0) {
                $parts[] = "{$label} " . Quantity::format($qty) . " {$this->unit}";
            }
        }

        return implode(', ', $parts);
    }
}
