<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Fleet\Vehicle;
use Tms\Geo\Locations;
use Tms\Orders\Order;
use Tms\Routing\DistanceMatrix;
use Tms\Settings\Depot;
use Tms\Settings\PlanningRules;
use Tms\Transport\Method;

/**
 * Planul unei zile (doar calcul, fără bază de date).
 *
 * Planificarea se face pe trasee, nu pe regiuni. Coletele sunt de obicei ușoare,
 * dar ocupă loc, așa că se calculează după volum și număr de cutii, nu după greutate.
 *
 *  1. Propunerea de pornire: comenzile mari pleacă cu flota proprie, cele mici prin
 *     curierul zonei. Mutările dispecerului au prioritate.
 *  2. Cursele flotei (FleetRoutes): comenzile mari, apoi cele mici aflate pe drum.
 *  3. Costurile: curierii pe colet, flota pe km.
 *
 * Distanțele sunt reale când le avem de la serverul de rutare, altfel estimate
 * (DistanceMatrix).
 */
final readonly class Planner
{
    /** @param list<Vehicle> $fleet */
    public function __construct(
        private PlanningRules $rules,
        private array $fleet,
        private Depot $depot,
        private DistanceMatrix $distances,
    ) {
    }

    /**
     * @param list<Order>               $orders comenzile planului, în ordinea primirii
     * @param array<string, MoveTarget> $moves  nr. comandă → unde a mutat-o dispecerul
     */
    public function compute(array $orders, array $moves, DateTimeImmutable $now): Plan
    {
        $assignments = array_map(
            fn (Order $order) => $this->propose($order, $moves[$order->number] ?? null),
            $orders,
        );
        $routes = (new FleetRoutes($this->emptyRoutes(), $this->rules))->build($assignments);
        $saved  = $this->charge($assignments);

        // de aici planul e gata: fiecare comandă devine un rezultat care nu se mai schimbă
        $results = [];
        foreach ($assignments as $assignment) {
            $results[spl_object_id($assignment)] = $assignment->result();
        }

        return new Plan(
            depot: ['name' => $this->depot->name, 'lat' => $this->depot->point->lat, 'lng' => $this->depot->point->lng],
            orders: array_map(static fn (Assignment $a) => $results[spl_object_id($a)], $assignments),
            trips: array_map(fn (Route $route) => Trip::of($route, $this->rules, $results), $routes),
            realDistances: $this->distances->isReal(),
            savedOnTheWay: $saved,
            lanes: $this->rules->carriers->lanes(),
            now: $now,
        );
    }

    /** 1. Propunerea de pornire pentru o comandă. */
    private function propose(Order $order, ?MoveTarget $move): Assignment
    {
        $km  = (int) round($this->distances->km($this->depot->point, $order->point));
        $big = $this->rules->isBig($order);

        if ($move !== null) {
            if ($move->carrierId !== null) {
                $carrier = $this->rules->carriers->find($move->carrierId);

                return $carrier !== null
                    ? new Assignment($order, $km, $big, true, null, Method::Curierat, $carrier, 'Mutată manual')
                    : new Assignment($order, $km, $big, true, null, Method::Neplanificat, null, 'Transportatorul ales nu mai e în Setări');
            }
            $pinned = $move->vehicleId !== null && $this->hasVehicle($move->vehicleId) ? $move->vehicleId : null;

            return new Assignment($order, $km, $big, true, $pinned, $move->method, null, 'Mutată manual');
        }
        if ($big) {
            return new Assignment($order, $km, true, false, null, Method::Flota, null, 'Comandă mare');
        }

        $carrier = $this->rules->smallCarrierFor($order->zone);
        $zone    = Locations::ZONES[$order->zone] ?? $order->zone;

        return new Assignment($order, $km, false, false, null, Method::Curierat, $carrier, "Comandă mică, nu e pe drumul mașinii · {$zone} → {$carrier->name}");
    }

    /** @return list<Route> */
    private function emptyRoutes(): array
    {
        return array_map(fn (Vehicle $vehicle) => new Route($vehicle, $this->depot->point, $this->distances), $this->fleet);
    }

    /**
     * 3. Costul pe colet pentru transportatori.
     *
     * @param list<Assignment> $assignments
     *
     * @return float cât economisim cu comenzile mici luate pe drum
     */
    private function charge(array $assignments): float
    {
        $saved = 0.0;
        foreach ($assignments as $order) {
            $cost = $this->rules->parcelCost($order->carrier(), $order->order);
            if ($cost !== null) {
                $order->charge($cost);
            }
            if ($order->isOnTheWay()) {
                $saved += $this->rules->courierCost($order->order);
            }
        }

        return $saved;
    }

    private function hasVehicle(string $id): bool
    {
        foreach ($this->fleet as $vehicle) {
            if ($vehicle->id === $id) {
                return true;
            }
        }

        return false;
    }
}
