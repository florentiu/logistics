<?php

namespace Tests\Support\InMemory;

use Tms\Fleet\FleetRepository;

final class InMemoryFleet implements FleetRepository
{
    /** @param list<array<string, mixed>> $vehicles rânduri ca în tabela vehicles */
    public function __construct(private readonly array $vehicles)
    {
    }

    public function all(): array
    {
        $rows = $this->vehicles;
        usort($rows, static fn ($a, $b) => $a['sort'] <=> $b['sort']);

        return array_map(static fn ($v) => [
            'id'     => $v['id'],
            'plate'  => $v['plate'],
            'type'   => $v['type'],
            'cargo'  => ['l' => (int) $v['cargo_l'], 'w' => (int) $v['cargo_w'], 'h' => (int) $v['cargo_h']],
            'driver' => $v['driver'],
        ], $rows);
    }
}
