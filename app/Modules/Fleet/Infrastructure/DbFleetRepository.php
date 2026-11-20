<?php

namespace App\Modules\Fleet\Infrastructure;

use App\Infrastructure\Rows;
use Illuminate\Database\ConnectionInterface;
use Tms\Fleet\FleetRepository;
use Tms\Fleet\Vehicle;

/** Mașinile din tabela vehicles (baza firmei). */
final class DbFleetRepository implements FleetRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function all(): array
    {
        return array_map(Vehicle::fromRow(...), Rows::all($this->db->table('vehicles')->orderBy('sort')->get()));
    }
}
