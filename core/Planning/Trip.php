<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Fleet\Vehicle;
use Tms\Settings\PlanningRules;

/** Cursa unei mașini în planul zilei, gata făcută: opririle în ordine, km, timp și cost. */
final readonly class Trip
{
    /** @param list<PlannedOrder> $stops în ordinea opririlor */
    public function __construct(
        public Vehicle $vehicle,
        public array $stops,
        public ?string $destination,
        public float $m3,
        public float $capacityM3,
        public int $km,
        public int $minutes,
        public int|float $cost,
        public bool $overloaded,
        public bool $tooLong,
    ) {
    }

    /**
     * Din cursa construită de FleetRoutes.
     *
     * @param array<int, PlannedOrder> $results rezultatul fiecărei comenzi, după spl_object_id (aceleași obiecte ca în Plan)
     */
    public static function of(Route $route, PlanningRules $rules, array $results): self
    {
        $km = (int) round($route->km());

        return new self(
            vehicle: $route->vehicle,
            stops: array_map(static fn (Assignment $stop) => $results[spl_object_id($stop)], $route->stops()),
            destination: $route->destination()?->order->city,
            m3: $route->m3(),
            capacityM3: $route->capacityM3(),
            km: $km,
            minutes: (int) round($route->minutes()),
            cost: $km * $rules->costPerKm,
            overloaded: $route->isOverloaded(),
            tooLong: $km > $rules->maxRouteKm,
        );
    }

    /** Mașina nu pleacă azi. */
    public function isEmpty(): bool
    {
        return ! $this->stops;
    }

    /** Oprirea comenzii date, dacă e pe cursa asta. */
    public function stopFor(string $orderNumber): ?PlannedOrder
    {
        foreach ($this->stops as $stop) {
            if ($stop->order->number === $orderNumber) {
                return $stop;
            }
        }

        return null;
    }

    /**
     * Forma din JSON-ul planului („vehicles”).
     *
     * @return array<string, mixed>
     */
    public function toArray(DateTimeImmutable $now): array
    {
        return $this->vehicle->toArray() + [
            'orders'      => array_map(static fn (PlannedOrder $o) => $o->toArray($now), $this->stops),
            'destination' => $this->destination,
            'm3'          => $this->m3,
            'capacityM3'  => $this->capacityM3,
            'km'          => $this->km,
            'minutes'     => $this->minutes,
            'cost'        => $this->cost,
            'overM3'      => $this->overloaded,
            'overKm'      => $this->tooLong,
        ];
    }
}
