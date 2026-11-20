<?php

namespace Tms\Warehouse;

use DateTimeImmutable;

/**
 * Lista de culegere a unei comenzi: de pe ce rafturi se ia fiecare produs (și ce lipsește
 * din stoc), apoi cât s-a cules și cine, apoi încărcarea. Fiecare pas e permis doar din
 * starea dinainte; altfel InvalidStockMove.
 */
final readonly class Pick
{
    /** @param list<PickLine> $lines */
    public function __construct(
        public ?int $id,
        public string $orderNumber,
        public string $client,
        public PickStatus $status,
        public array $lines,
        public DateTimeImmutable $createdAt,
        public ?DateTimeImmutable $pickedAt = null,
        public ?DateTimeImmutable $loadedAt = null,
        public string $picker = '',
    ) {
    }

    /** @param list<PickLine> $lines */
    public static function prepare(string $orderNumber, string $client, array $lines, DateTimeImmutable $at): self
    {
        if ($lines === []) {
            throw new InvalidStockMove("Comanda {$orderNumber} nu are produse de cules (niciun cod de produs).");
        }

        return new self(null, $orderNumber, $client, PickStatus::Open, $lines, $at);
    }

    /**
     * Culegerea: cât s-a luat din fiecare rând cu raft (după poziția lui în listă). Un
     * rând fără cantitate se ia întreg.
     *
     * @param array<int, float> $picked poziția rândului → cât s-a cules
     */
    public function pick(array $picked, string $picker, DateTimeImmutable $at): self
    {
        if ($this->status !== PickStatus::Open) {
            throw new InvalidStockMove("Comanda {$this->orderNumber} e „{$this->status->title()}”: nu mai e de cules.");
        }
        $lines = [];
        foreach ($this->lines as $i => $line) {
            if ($line->isMissing()) {
                $lines[] = $line->withPicked(0.0);

                continue;
            }
            $qty = $picked[$i] ?? $line->quantity;
            if ($qty < 0 || $qty > $line->quantity) {
                throw new InvalidStockMove("{$line->name} de pe {$line->location}: se culeg între 0 și {$line->quantity} {$line->unit}.");
            }
            $lines[] = $line->withPicked($qty);
        }

        return new self($this->id, $this->orderNumber, $this->client, PickStatus::Picked, $lines, $this->createdAt, $at, null, $picker);
    }

    /**
     * Lipsurile căutate din nou în stoc: aceeași listă, cu rândurile noi. Doar cât e de cules.
     *
     * @param list<PickLine> $lines
     */
    public function refilled(array $lines): self
    {
        if ($this->status !== PickStatus::Open) {
            throw new InvalidStockMove("Comanda {$this->orderNumber} e „{$this->status->title()}”: nu se mai completează.");
        }

        return new self($this->id, $this->orderNumber, $this->client, $this->status, $lines, $this->createdAt);
    }

    /** Marfa culeasă a plecat cu transportul. */
    public function load(DateTimeImmutable $at): self
    {
        if ($this->status !== PickStatus::Picked) {
            throw new InvalidStockMove("Comanda {$this->orderNumber} e „{$this->status->title()}”: se încarcă doar după culegere.");
        }

        return new self($this->id, $this->orderNumber, $this->client, PickStatus::Loaded, $this->lines, $this->createdAt, $this->pickedAt, $at, $this->picker);
    }

    /** Lipsește ceva: fie n-a avut stoc, fie s-a cules mai puțin. */
    public function isShort(): bool
    {
        return array_any($this->lines, static fn (PickLine $l) => $l->isMissing() || ($l->picked !== null && $l->picked < $l->quantity));
    }
}
