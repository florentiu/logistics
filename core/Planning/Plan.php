<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Geo\Locations;
use Tms\Transport\Method;

/**
 * Ce a hotărât planificarea pentru comenzile unei zile: pe unde pleacă fiecare
 * comandă și cursele flotei. Îl face Planner; după aceea doar se citește.
 */
final readonly class Plan
{
    /**
     * @param array{name: string, lat: float, lng: float} $depot
     * @param list<PlannedOrder>                          $orders în ordinea primirii
     * @param list<Trip>                                  $trips  câte una pe mașină, în ordinea din flotă
     * @param float                                       $savedOnTheWay lei economisiți cu comenzile mici luate pe drum
     * @param list<string>                                $lanes  coloanele: neplanificat, flota, apoi transportatorii
     */
    public function __construct(
        public array $depot,
        public array $orders,
        public array $trips,
        public bool $realDistances,
        public float $savedOnTheWay,
        public array $lanes,
        private DateTimeImmutable $now,
    ) {
    }

    public function order(string $number): ?PlannedOrder
    {
        foreach ($this->orders as $order) {
            if ($order->order->number === $number) {
                return $order;
            }
        }

        return null;
    }

    public function trip(string $vehicleId): ?Trip
    {
        foreach ($this->trips as $trip) {
            if ($trip->vehicle->id === $vehicleId) {
                return $trip;
            }
        }

        return null;
    }

    /** @return list<PlannedOrder> */
    public function ordersWith(Method $method): array
    {
        return array_values(array_filter($this->orders, static fn (PlannedOrder $o) => $o->is($method)));
    }

    /** @return list<PlannedOrder> comenzile dintr-o coloană („flota”, „platforma” …) */
    public function ordersIn(string $lane): array
    {
        return array_values(array_filter($this->orders, static fn (PlannedOrder $o) => $o->lane() === $lane));
    }

    /** @return list<string> */
    public function numbersIn(string $lane): array
    {
        return array_map(static fn (PlannedOrder $o) => $o->order->number, $this->ordersIn($lane));
    }

    /** @return list<PlannedOrder> comenzile mici luate de mașini pentru că sunt pe drum */
    public function onTheWay(): array
    {
        return array_values(array_filter($this->orders, static fn (PlannedOrder $o) => $o->onTheWay));
    }

    /** @return list<Trip> cursele încărcate peste volumul util */
    public function overloadedTrips(): array
    {
        return array_values(array_filter($this->trips, static fn (Trip $t) => $t->overloaded));
    }

    /** @return list<string> */
    public function numbers(Method $method): array
    {
        return array_map(static fn (PlannedOrder $o) => $o->order->number, $this->ordersWith($method));
    }

    /**
     * Forma din JSON-ul planului.
     *
     * @return array<string, mixed>
     */
    public function toArray(): array
    {
        return [
            'depot'     => $this->depot,
            'orders'    => array_map(fn (PlannedOrder $o) => $o->toArray($this->now), $this->orders),
            'vehicles'  => array_map(fn (Trip $t) => $t->toArray($this->now), $this->trips),
            'totals'    => $this->totals(),
            'byZone'    => $this->byZone(),
            'onTheWay'  => ['count' => count($this->onTheWay()), 'saved' => round($this->savedOnTheWay)],
            'distances' => $this->realDistances ? 'reale' : 'estimate',
        ];
    }

    /**
     * Pe fiecare coloană (metodă sau transportator): câte comenzi, kg, m³, colete și cât costă.
     *
     * @return array<string, array{count: int, kg: int|float, m3: int|float, parcels: int, cost: int|float}>
     */
    private function totals(): array
    {
        $totals = [];
        foreach ($this->lanes as $lane) {
            $list = $this->ordersIn($lane);

            $totals[$lane] = [
                'count'   => count($list),
                'kg'      => array_sum(array_map(static fn (PlannedOrder $o) => $o->order->kg, $list)),
                'm3'      => array_sum(array_map(static fn (PlannedOrder $o) => $o->order->m3, $list)),
                'parcels' => array_sum(array_map(static fn (PlannedOrder $o) => $o->order->parcels, $list)),
                'cost'    => $lane === Method::Flota->value
                    ? array_sum(array_map(static fn (Trip $t) => $t->cost, $this->trips))
                    : array_sum(array_map(static fn (PlannedOrder $o) => $o->cost, $list)),
            ];
        }

        return $totals;
    }

    /**
     * Pe fiecare zonă: câte comenzi are și pe unde pleacă.
     *
     * @return list<array<string, int|string>>
     */
    private function byZone(): array
    {
        $rows = [];
        foreach (Locations::ZONES as $id => $name) {
            $list = array_filter($this->orders, static fn (PlannedOrder $o) => $o->order->zone === $id);
            $row  = ['id' => $id, 'name' => $name, 'total' => count($list)];
            foreach ($this->lanes as $lane) {
                $row[$lane] = count(array_filter($list, static fn (PlannedOrder $o) => $o->lane() === $lane));
            }
            $rows[] = $row;
        }

        return $rows;
    }
}
