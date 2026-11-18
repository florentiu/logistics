<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Fleet\FleetRepository;

/** Mașinile din tabela vehicles. */
final class DbFleetRepository implements FleetRepository
{
    public function __construct(private readonly BaseConnection $db)
    {
    }

    public function all(): array
    {
        $rows = $this->db->table('vehicles')->orderBy('sort')->get()->getResultArray();

        return array_map(static fn ($v) => [
            'id'      => $v['id'],
            'plate'   => $v['plate'],
            'type'    => $v['type'],
            'cargo'   => ['l' => (int) $v['cargo_l'], 'w' => (int) $v['cargo_w'], 'h' => (int) $v['cargo_h']],
            'driver'  => $v['driver'],
        ], $rows);
    }
}
