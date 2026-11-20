<?php

namespace App\Modules\Orders\Infrastructure;

use App\Infrastructure\Rows;
use Illuminate\Database\ConnectionInterface;
use Tms\Orders\Order;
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
        return array_map(Order::fromRow(...), Rows::all($query->orderBy('received_at')->orderBy('id')->get()));
    }

    public function find(string $number): ?Order
    {
        $row = Rows::one($this->db->table('orders')->where('number', $number)->orderBy('id')->first());

        return $row !== null ? Order::fromRow($row) : null;
    }

    public function findMany(array $numbers): array
    {
        $found = [];
        foreach (array_chunk(array_values(array_unique($numbers)), 500) as $chunk) {
            foreach (Rows::all($this->db->table('orders')->whereIn('number', $chunk)->orderBy('id')->get()) as $row) {
                $found[(string) $row['number']] ??= Order::fromRow($row); // ca find(): primul primit
            }
        }

        return $found;
    }
}
