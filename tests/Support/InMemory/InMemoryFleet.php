<?php

namespace Tests\Support\InMemory;

use Tms\Fleet\FleetRepository;
use Tms\Fleet\Vehicle;

final class InMemoryFleet implements FleetRepository
{
    /** @param list<array<string, mixed>> $rows rânduri ca în tabela vehicles */
    public function __construct(private readonly array $rows)
    {
    }

    public function all(): array
    {
        $rows = $this->rows;
        usort($rows, static fn ($a, $b) => $a['sort'] <=> $b['sort']);

        return array_map(Vehicle::fromRow(...), $rows);
    }
}
