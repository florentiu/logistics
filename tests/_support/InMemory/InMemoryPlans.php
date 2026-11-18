<?php

namespace Tests\Support\InMemory;

use Tms\Planning\PlanRepository;

final class InMemoryPlans implements PlanRepository
{
    private array $moves = [];

    /** @var array<string, string> zi → confirmat la */
    private array $plans = [];

    /** @var array<string, list<array>> zi → ce s-a confirmat */
    private array $items = [];

    public function moves(): array
    {
        return $this->moves;
    }

    public function saveMove(string $orderNumber, string $target, string $movedAt): void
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

    public function confirmedAt(string $planDate): ?string
    {
        return $this->plans[$planDate] ?? null;
    }

    public function saveSnapshot(string $planDate, string $confirmedAt, array $items): void
    {
        $this->plans[$planDate] = $confirmedAt;
        $this->items[$planDate] = $items;
    }

    public function deleteSnapshot(string $planDate): void
    {
        unset($this->plans[$planDate], $this->items[$planDate]);
    }

    public function confirmedTransport(array $orderNumbers): array
    {
        $result = [];
        foreach (array_merge(...array_values($this->items) ?: [[]]) as $item) {
            if (in_array($item['order_number'], $orderNumbers, true)) {
                $result[$item['order_number']] = ['method' => $item['method'], 'reason' => $item['reason']];
            }
        }

        return $result;
    }

    public function confirmedNumbersWithMethod(string $method): array
    {
        $items = array_merge(...array_values($this->items) ?: [[]]);

        return array_column(array_filter($items, static fn ($i) => $i['method'] === $method), 'order_number');
    }
}
