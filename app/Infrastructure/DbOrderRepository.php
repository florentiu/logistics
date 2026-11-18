<?php

namespace App\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Tms\Orders\OrderNumber;
use Tms\Orders\OrderRepository;

/** Comenzile din tabela orders (baza firmei). */
final class DbOrderRepository implements OrderRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function between(string $from, ?string $to): array
    {
        $query = $this->db->table('orders')->where('received_at', '>=', $from);
        if ($to !== null) {
            $query->where('received_at', '<', $to);
        }

        // id după oră: la aceeași oră, ordinea în care au fost primite
        return Rows::all($query->orderBy('received_at')->orderBy('id')->get());
    }

    public function find(string $number): ?array
    {
        return Rows::one($this->db->table('orders')->where('number', $number)->orderBy('id')->first());
    }

    public function nextNumber(): string
    {
        return OrderNumber::next((int) ($this->db->table('orders')->max('id') ?? 0));
    }

    public function add(array $row): void
    {
        $this->db->table('orders')->insert($row);
    }
}
