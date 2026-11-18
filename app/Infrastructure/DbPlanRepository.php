<?php

namespace App\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Tms\Planning\PlanRepository;

/** Mutările (order_moves) și planurile confirmate (plans + plan_items), în baza firmei. */
final class DbPlanRepository implements PlanRepository
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function moves(): array
    {
        return $this->db->table('order_moves')->pluck('target', 'order_number')->all();
    }

    public function saveMove(string $orderNumber, string $target, string $movedAt): void
    {
        $this->db->table('order_moves')->updateOrInsert(['order_number' => $orderNumber], ['target' => $target, 'moved_at' => $movedAt]);
    }

    public function deleteMove(string $orderNumber): void
    {
        $this->db->table('order_moves')->where('order_number', $orderNumber)->delete();
    }

    public function clearMoves(): void
    {
        $this->db->table('order_moves')->delete();
    }

    public function confirmedAt(string $planDate): ?string
    {
        return $this->db->table('plans')->where('plan_date', $planDate)->value('confirmed_at');
    }

    public function saveSnapshot(string $planDate, string $confirmedAt, array $items): void
    {
        $this->db->transaction(function () use ($planDate, $confirmedAt, $items) {
            $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
            $this->db->table('plans')->updateOrInsert(['plan_date' => $planDate], ['confirmed_at' => $confirmedAt]);

            $rows = array_map(static fn ($item) => ['plan_date' => $planDate] + $item, $items);
            foreach (array_chunk($rows, 100) as $chunk) {
                $this->db->table('plan_items')->insert($chunk);
            }
        });
    }

    public function deleteSnapshot(string $planDate): void
    {
        $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
        $this->db->table('plans')->where('plan_date', $planDate)->delete();
    }

    public function confirmedTransport(array $orderNumbers): array
    {
        $result = [];
        foreach ($this->db->table('plan_items')->whereIn('order_number', $orderNumbers)->orderBy('id')->get() as $row) {
            $result[$row->order_number] = ['method' => $row->method, 'reason' => $row->reason];
        }

        return $result;
    }

    public function confirmedNumbersWithMethod(string $method): array
    {
        return $this->db->table('plan_items')->where('method', $method)->orderBy('id')->pluck('order_number')->all();
    }
}
