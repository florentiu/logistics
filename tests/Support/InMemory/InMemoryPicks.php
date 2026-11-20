<?php

namespace Tests\Support\InMemory;

use Tms\Warehouse\Pick;
use Tms\Warehouse\PickLine;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;

final class InMemoryPicks implements PickRepository
{
    /** @var array<int, Pick> id → listă */
    private array $picks = [];

    public function find(int $id): ?Pick
    {
        return $this->picks[$id] ?? null;
    }

    public function forOrder(string $orderNumber): ?Pick
    {
        return array_find($this->picks, static fn (Pick $p) => $p->orderNumber === $orderNumber);
    }

    public function forOrders(array $orderNumbers): array
    {
        $found = [];
        foreach ($this->picks as $pick) {
            if (in_array($pick->orderNumber, $orderNumbers, true)) {
                $found[$pick->orderNumber] = $pick;
            }
        }

        return $found;
    }

    public function withStatus(PickStatus $status): array
    {
        $since = static fn (Pick $p) => match ($status) {
            PickStatus::Open   => $p->createdAt,
            PickStatus::Picked => $p->pickedAt,
            PickStatus::Loaded => $p->loadedAt,
        };
        $found = array_values(array_filter($this->picks, static fn (Pick $p) => $p->status === $status));
        usort($found, static fn (Pick $a, Pick $b) => [$since($a), $a->id] <=> [$since($b), $b->id]);

        return $found;
    }

    public function reserved(): array
    {
        $reserved = [];
        foreach ($this->withStatus(PickStatus::Open) as $pick) {
            foreach (array_filter($pick->lines, static fn (PickLine $l) => ! $l->isMissing()) as $line) {
                $key            = "{$line->location}|{$line->sku}";
                $reserved[$key] = ($reserved[$key] ?? 0.0) + $line->quantity;
            }
        }

        return $reserved;
    }

    public function save(Pick $pick): Pick
    {
        $id = $pick->id ?? count($this->picks) + 1;

        return $this->picks[$id] = new Pick($id, $pick->orderNumber, $pick->client, $pick->status, $pick->lines, $pick->createdAt, $pick->pickedAt, $pick->loadedAt, $pick->picker);
    }
}
