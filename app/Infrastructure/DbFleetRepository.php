<?php

namespace App\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Tms\Fleet\FleetRepository;

/** Mașinile din tabela vehicles (baza firmei). */
final class DbFleetRepository implements FleetRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function all(): array
    {
        return array_map(static fn ($v) => [
            'id'     => $v['id'],
            'plate'  => $v['plate'],
            'type'   => $v['type'],
            'cargo'  => ['l' => (int) $v['cargo_l'], 'w' => (int) $v['cargo_w'], 'h' => (int) $v['cargo_h']],
            'driver' => $v['driver'],
        ], Rows::all($this->db->table('vehicles')->orderBy('sort')->get()));
    }
}
