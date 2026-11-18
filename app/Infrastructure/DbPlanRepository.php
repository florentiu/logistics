<?php

namespace App\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanRepository;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/** Mutările (order_moves) și planurile confirmate (plans + plan_items), în baza firmei. */
final class DbPlanRepository implements PlanRepository
{
    private const AT = 'Y-m-d H:i:s';

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function moves(): array
    {
        $moves = [];
        foreach ($this->db->table('order_moves')->pluck('target', 'order_number') as $number => $target) {
            $move = MoveTarget::parse((string) $target);
            if ($move !== null) {
                $moves[$number] = $move;
            }
        }

        return $moves;
    }

    public function saveMove(string $orderNumber, MoveTarget $target, DateTimeImmutable $at): void
    {
        $this->db->table('order_moves')->updateOrInsert(['order_number' => $orderNumber], ['target' => (string) $target, 'moved_at' => $at->format(self::AT)]);
    }

    public function deleteMove(string $orderNumber): void
    {
        $this->db->table('order_moves')->where('order_number', $orderNumber)->delete();
    }

    public function clearMoves(): void
    {
        $this->db->table('order_moves')->delete();
    }

    public function confirmedAt(string $planDate): ?DateTimeImmutable
    {
        $at = $this->db->table('plans')->where('plan_date', $planDate)->value('confirmed_at');

        return $at !== null ? new DateTimeImmutable($at) : null;
    }

    public function saveSnapshot(string $planDate, DateTimeImmutable $at, array $orders): void
    {
        $rows = array_map(static fn (PlannedOrder $o) => [
            'plan_date'    => $planDate,
            'order_number' => $o->order->number,
            'method'       => $o->method->value,
            'vehicle_id'   => $o->vehicleId,
            'stop'         => $o->stop,
            'reason'       => $o->reason,
        ], $orders);

        $this->db->transaction(function () use ($planDate, $at, $rows) {
            $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
            $this->db->table('plans')->updateOrInsert(['plan_date' => $planDate], ['confirmed_at' => $at->format(self::AT)]);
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
        $found = [];
        foreach ($this->db->table('plan_items')->whereIn('order_number', $orderNumbers)->orderBy('id')->get() as $row) {
            $method = Method::tryFrom((string) $row->method);
            if ($method !== null) {
                $found[$row->order_number] = OrderTransport::by($method, $row->reason);
            }
        }

        return $found;
    }

    public function confirmedNumbersWithMethod(Method $method): array
    {
        return $this->db->table('plan_items')->where('method', $method->value)->orderBy('id')->pluck('order_number')->all();
    }
}
