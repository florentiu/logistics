<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlanItem;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanRepository;

final class InMemoryPlans implements PlanRepository
{
    /** @var array<string, MoveTarget> */
    private array $moves = [];

    /** @var array<string, DateTimeImmutable> zi → confirmat la */
    private array $plans = [];

    /** @var array<string, list<PlannedOrder>> zi → ce s-a confirmat */
    private array $items = [];

    public function moves(): array
    {
        return $this->moves;
    }

    public function saveMove(string $orderNumber, MoveTarget $target, DateTimeImmutable $at): void
    {
        $this->moves[$orderNumber] = $target;
    }

    public function deleteMove(string $orderNumber): void
    {
        unset($this->moves[$orderNumber]);
    }

    public function clearMoves(): void
    {
        $this->moves = [];
    }

    public function confirmedAt(string $planDate): ?DateTimeImmutable
    {
        return $this->plans[$planDate] ?? null;
    }

    public function saveSnapshot(string $planDate, DateTimeImmutable $at, array $orders): void
    {
        $this->plans[$planDate] = $at;
        $this->items[$planDate] = $orders;
    }

    public function deleteSnapshot(string $planDate): void
    {
        unset($this->plans[$planDate], $this->items[$planDate]);
    }

    public function lastConfirmedDay(string $until): ?string
    {
        $days = array_filter(array_keys($this->plans), static fn (string $day) => $day <= $until);

        return $days === [] ? null : max($days);
    }

    public function confirmedItems(string $planDate): array
    {
        return array_map(static fn (PlannedOrder $o) => new PlanItem($o->order->number, $o->lane(), $o->vehicleId, $o->stop), $this->items[$planDate] ?? []);
    }

    public function confirmedLanes(array $orderNumbers): array
    {
        $found = [];
        foreach ($this->confirmed() as $item) {
            if (in_array($item->order->number, $orderNumbers, true)) {
                $found[$item->order->number] = ['lane' => $item->lane(), 'reason' => $item->reason];
            }
        }

        return $found;
    }

    public function confirmedNumbersIn(string $lane): array
    {
        return array_values(array_map(
            static fn (PlannedOrder $item) => $item->order->number,
            array_filter($this->confirmed(), static fn (PlannedOrder $item) => $item->lane() === $lane),
        ));
    }

    /** @return list<PlannedOrder> tot ce s-a confirmat, zi după zi */
    private function confirmed(): array
    {
        return array_merge(...array_values($this->items) ?: [[]]);
    }
}
