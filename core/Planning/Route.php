<?php

namespace Tms\Planning;

use Tms\Fleet\Vehicle;
use Tms\Geo\Point;
use Tms\Orders\Order;
use Tms\Routing\DistanceMatrix;

/**
 * Cursa unei mașini, în timp ce se planifică: opririle în ordine, volumul
 * încărcat și lungimea drumului (depozit → opriri → depozit).
 */
final class Route
{
    /** O mașină nu se umple niciodată 100% din volum. */
    private const USABLE_VOLUME = 0.85;

    /** @var list<PlannedOrder> */
    private array $stops = [];
    private float $m3    = 0.0;
    private float $km    = 0.0;

    public function __construct(
        public readonly Vehicle $vehicle,
        private readonly Point $depot,
        private readonly DistanceMatrix $distances,
    ) {
    }

    public function isEmpty(): bool
    {
        return ! $this->stops;
    }

    /** @return list<PlannedOrder> */
    public function stops(): array
    {
        return $this->stops;
    }

    public function km(): float
    {
        return $this->km;
    }

    public function minutes(): float
    {
        return $this->distances->roundTripMinutes($this->depot, $this->points($this->stops));
    }

    public function m3(): float
    {
        return $this->m3;
    }

    public function capacityM3(): float
    {
        return $this->vehicle->capacityM3();
    }

    public function isOverloaded(): bool
    {
        return $this->m3 > $this->usableM3();
    }

    /** Încape după volum (coletele sunt ușoare; greutatea nu contează). */
    public function fits(Order $order): bool
    {
        return $this->m3 + $order->m3 <= $this->usableM3();
    }

    /** Locul din cursă unde comanda lungește cel mai puțin drumul. */
    public function insertion(Order $order): Insertion
    {
        $points = $this->points($this->stops);
        $last   = count($points);
        $best   = new Insertion(INF, 0);

        for ($p = 0; $p <= $last; $p++) {
            $before = $p === 0 ? $this->depot : $points[$p - 1];
            $after  = $p === $last ? $this->depot : $points[$p];
            $extra  = $this->distances->km($before, $order->point)
                + $this->distances->km($order->point, $after)
                - $this->distances->km($before, $after);
            if ($extra < $best->extraKm) {
                $best = new Insertion($extra, $p);
            }
        }

        return $best;
    }

    public function insert(PlannedOrder $order, Insertion $at): void
    {
        array_splice($this->stops, $at->position, 0, [$order]);
        $this->m3 += $order->order->m3;
        $this->km  = $this->lengthOf($this->stops);
        $order->assignTo($this->vehicle->id);
    }

    /** Scurtează drumul (2-opt): inversează bucăți din ordinea opririlor cât timp drumul scade. */
    public function optimize(): void
    {
        $stops    = $this->stops;
        $n        = count($stops);
        $improved = $n > 2;

        while ($improved) {
            $improved = false;
            $current  = $this->lengthOf($stops);
            for ($i = 0; $i < $n - 1; $i++) {
                for ($k = $i + 1; $k < $n; $k++) {
                    $candidate = [...array_slice($stops, 0, $i), ...array_reverse(array_slice($stops, $i, $k - $i + 1)), ...array_slice($stops, $k + 1)];
                    $km        = $this->lengthOf($candidate);
                    if ($km < $current - 0.01) {
                        $stops    = $candidate;
                        $current  = $km;
                        $improved = true;
                    }
                }
            }
        }

        $this->stops = $stops;
        $this->km    = $this->lengthOf($stops);
    }

    /** Oprirea cea mai îndepărtată de depozit: capătul cursei. */
    public function destination(): ?PlannedOrder
    {
        $end = null;
        foreach ($this->stops as $stop) {
            if ($end === null || $stop->km > $end->km) {
                $end = $stop;
            }
        }

        return $end;
    }

    private function usableM3(): float
    {
        return $this->capacityM3() * self::USABLE_VOLUME;
    }

    /** @param list<PlannedOrder> $stops */
    private function lengthOf(array $stops): float
    {
        return $this->distances->roundTripKm($this->depot, $this->points($stops));
    }

    /**
     * @param list<PlannedOrder> $stops
     *
     * @return list<Point>
     */
    private function points(array $stops): array
    {
        return array_map(static fn (PlannedOrder $stop) => $stop->order->point, $stops);
    }
}
