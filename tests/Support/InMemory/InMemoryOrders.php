<?php

namespace Tests\Support\InMemory;

use Tms\Orders\OrderNumber;
use Tms\Orders\OrderRepository;

final class InMemoryOrders implements OrderRepository
{
    /** @param list<array<string, mixed>> $rows */
    public function __construct(private array $rows = [])
    {
        usort($this->rows, static fn ($a, $b) => $a['received_at'] <=> $b['received_at']);
    }

    public function find(string $number): ?array
    {
        return current(array_filter($this->rows, static fn ($r) => $r['number'] === $number)) ?: null;
    }

    public function nextNumber(): string
    {
        return OrderNumber::next(count($this->rows));
    }

    public function add(array $row): void
    {
        $this->rows[] = $row;
    }

    public function between(string $from, ?string $to): array
    {
        return array_values(array_filter($this->rows, static fn ($r) => $r['received_at'] >= $from && ($to === null || $r['received_at'] < $to)));
    }
}
