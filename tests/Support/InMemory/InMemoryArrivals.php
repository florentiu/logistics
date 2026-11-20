<?php

namespace Tests\Support\InMemory;

use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\ArrivalStatus;

final class InMemoryArrivals implements ArrivalRepository
{
    /** @var array<int, Arrival> */
    private array $arrivals = [];

    public function find(int $id): ?Arrival
    {
        return $this->arrivals[$id] ?? null;
    }

    public function findByNumber(string $number): ?Arrival
    {
        return array_find($this->arrivals, static fn (Arrival $a) => $a->number === $number);
    }

    public function ofDay(string $date): array
    {
        $day = array_values(array_filter($this->arrivals, static fn (Arrival $a) => $a->expectedAt->format('Y-m-d') === $date));
        usort($day, static fn (Arrival $a, Arrival $b) => [$a->expectedAt, $a->id] <=> [$b->expectedAt, $b->id]);

        return $day;
    }

    public function unloadingAt(int $dock): ?Arrival
    {
        return array_find($this->arrivals, static fn (Arrival $a) => $a->dock === $dock && $a->status === ArrivalStatus::Unloading);
    }

    public function withOpenIssues(): array
    {
        $open = array_values(array_filter($this->arrivals, static fn (Arrival $a) => $a->hasOpenIssues()));
        usort($open, static fn (Arrival $a, Arrival $b) => [$a->receivedAt, $a->id] <=> [$b->receivedAt, $b->id]);

        return $open;
    }

    public function save(Arrival $arrival): Arrival
    {
        $id    = $arrival->id ?? count($this->arrivals) + 1;
        $saved = new Arrival($id, $arrival->number, $arrival->supplier, $arrival->supplierCui, $arrival->expectedAt, $arrival->slotMinutes, $arrival->dock, $arrival->plate, $arrival->lines, $arrival->status, $arrival->announcedAt, $arrival->arrivedAt, $arrival->dockedAt, $arrival->receivedAt, $arrival->departedAt, $arrival->resolvedAt, $arrival->resolution);

        return $this->arrivals[$id] = $saved;
    }
}
