<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\StockMove;
use Tms\Warehouse\WarehouseRepository;

final class InMemoryWarehouse implements WarehouseRepository
{
    /** @var array<string, Location> */
    private array $locations = [];

    /** @var array<string, StockItem> locație|produs → stoc */
    private array $stock = [];

    /** @var list<StockMove> */
    private array $moves = [];

    public function locations(): array
    {
        $all = array_values($this->locations);
        usort($all, static fn (Location $a, Location $b) => [! $a->isRack(), $a->row, $a->column, $a->level] <=> [! $b->isRack(), $b->row, $b->column, $b->level]);

        return $all;
    }

    public function location(string $code): ?Location
    {
        return $this->locations[$code] ?? null;
    }

    public function saveLocation(Location $location): void
    {
        $this->locations[$location->code] = $location;
    }

    public function stock(): array
    {
        $all = array_values($this->stock);
        usort($all, static fn (StockItem $a, StockItem $b) => [$a->productCode, $a->location] <=> [$b->productCode, $b->location]);

        return $all;
    }

    public function stockAt(string $location): array
    {
        return array_values(array_filter($this->stock(), static fn (StockItem $i) => $i->location === $location));
    }

    public function stockOf(string $productCode): array
    {
        $found = array_values(array_filter($this->stock, static fn (StockItem $i) => $i->productCode === $productCode));
        usort($found, static fn (StockItem $a, StockItem $b) => [$a->since, $a->location] <=> [$b->since, $b->location]);

        return $found;
    }

    public function record(StockMove $move): void
    {
        if ($move->from !== null) {
            $this->change($move->from, $move, -$move->quantity);
        }
        if ($move->to !== null) {
            $this->change($move->to, $move, $move->quantity);
        }
        $this->moves[] = $move;
    }

    public function hasReceipt(string $reference, string $productCode): bool
    {
        return array_any($this->moves, static fn (StockMove $m) => $m->kind === MoveKind::Receipt && $m->reference === $reference && $m->productCode === $productCode);
    }

    public function receiptsBetween(DateTimeImmutable $from, DateTimeImmutable $to): array
    {
        $found = array_values(array_filter($this->moves, static fn (StockMove $m) => $m->kind === MoveKind::Receipt && $m->at > $from && $m->at <= $to));
        usort($found, static fn (StockMove $a, StockMove $b) => $a->at <=> $b->at);

        return $found;
    }

    public function movesOn(DateTimeImmutable $day): array
    {
        return array_reverse(array_values(array_filter($this->moves, static fn (StockMove $m) => $m->at->format('Y-m-d') === $day->format('Y-m-d'))));
    }

    private function change(string $location, StockMove $move, float $delta): void
    {
        $key = "{$location}|{$move->productCode}";
        $qty = ($this->stock[$key]->quantity ?? 0.0) + $delta;
        if ($qty <= 0.0005) {
            unset($this->stock[$key]);

            return;
        }
        $this->stock[$key] = new StockItem($location, $move->productCode, $move->productName, $move->unit, round($qty, 3), $move->at);
    }
}
