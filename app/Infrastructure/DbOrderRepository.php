<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Orders\OrderRepository;

/** Comenzile din tabela orders. */
final class DbOrderRepository implements OrderRepository
{
    public function __construct(private readonly BaseConnection $db)
    {
    }

    public function between(string $from, ?string $to): array
    {
        $query = $this->db->table('orders')->where('received_at >=', $from);
        if ($to !== null) {
            $query->where('received_at <', $to);
        }

        return $query->orderBy('received_at')->get()->getResultArray();
    }
}
