<?php

namespace Tests\Support\InMemory;

use Tms\Orders\Order;
use Tms\Orders\OrderRepository;

final class InMemoryOrders implements OrderRepository
{
    /** @var list<Order> */
    private array $orders;

    /** @param list<array<string, mixed>> $rows rânduri ca în tabela orders */
    public function __construct(array $rows = [])
    {
        usort($rows, static fn ($a, $b) => $a['received_at'] <=> $b['received_at']);
        $this->orders = array_map(Order::fromRow(...), $rows);
    }

    public function find(string $number): ?Order
    {
        foreach ($this->orders as $order) {
            if ($order->number === $number) {
                return $order;
            }
        }

        return null;
    }

    public function findMany(array $numbers): array
    {
        $found = [];
        foreach ($this->orders as $order) {
            if (in_array($order->number, $numbers, true)) {
                $found[$order->number] ??= $order;
            }
        }

        return $found;
    }

    public function between(string $from, ?string $to): array
    {
        return array_values(array_filter(
            $this->orders,
            static fn (Order $o) => $o->receivedAt >= $from && ($to === null || $o->receivedAt < $to),
        ));
    }
}
