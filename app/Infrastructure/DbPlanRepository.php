<?php

namespace App\Infrastructure;

use CodeIgniter\Database\BaseConnection;
use Tms\Planning\PlanRepository;

/** Mutările (order_moves) și planurile confirmate (plans + plan_items). */
final class DbPlanRepository implements PlanRepository
{
    public function __construct(private readonly BaseConnection $db)
    {
    }

    public function moves(): array
    {
        $rows = $this->db->table('order_moves')->get()->getResultArray();

        return array_column($rows, 'target', 'order_number');
    }

    public function saveMove(string $orderNumber, string $target, string $movedAt): void
    {
        $this->db->table('order_moves')->replace(['order_number' => $orderNumber, 'target' => $target, 'moved_at' => $movedAt]);
    }

    public function deleteMove(string $orderNumber): void
    {
        $this->db->table('order_moves')->where('order_number', $orderNumber)->delete();
    }

    public function clearMoves(): void
    {
        $this->db->table('order_moves')->truncate();
    }

    public function confirmedAt(string $planDate): ?string
    {
        $row = $this->db->table('plans')->where('plan_date', $planDate)->get()->getRowArray();

        return $row ? $row['confirmed_at'] : null;
    }

    public function saveSnapshot(string $planDate, string $confirmedAt, array $items): void
    {
        $this->db->transStart();
        $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
        $this->db->table('plans')->replace(['plan_date' => $planDate, 'confirmed_at' => $confirmedAt]);

        $rows = array_map(static fn ($item) => ['plan_date' => $planDate] + $item, $items);
        foreach (array_chunk($rows, 100) as $chunk) {
            $this->db->table('plan_items')->insertBatch($chunk);
        }
        $this->db->transComplete();
    }

    public function deleteSnapshot(string $planDate): void
    {
        $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
        $this->db->table('plans')->where('plan_date', $planDate)->delete();
    }

    public function confirmedTransport(array $orderNumbers): array
    {
        $rows   = $this->db->table('plan_items')->whereIn('order_number', $orderNumbers)->get()->getResultArray();
        $result = [];
        foreach ($rows as $row) {
            $result[$row['order_number']] = ['method' => $row['method'], 'reason' => $row['reason']];
        }

        return $result;
    }

    public function confirmedNumbersWithMethod(string $method): array
    {
        return array_column(
            $this->db->table('plan_items')->select('order_number')->where('method', $method)->get()->getResultArray(),
            'order_number',
        );
    }
}
