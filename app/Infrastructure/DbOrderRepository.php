<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Orders\OrderNumber;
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

    public function find(string $number): ?array
    {
        return $this->db->table('orders')->where('number', $number)->orderBy('id')->limit(1)->get()->getRowArray();
    }

    public function nextNumber(): string
    {
        $last = $this->db->table('orders')->selectMax('id')->get()->getRowArray()['id'] ?? 0;

        return OrderNumber::next((int) $last);
    }

    public function add(array $row): void
    {
        $this->db->table('orders')->insert($row);
    }
}
