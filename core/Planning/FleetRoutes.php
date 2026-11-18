<?php

namespace Tms\Planning;

use Tms\Orders\Order;
use Tms\Settings\PlanningRules;
use Tms\Transport\Method;

/**
 * Cursele flotei proprii, construite pe rând, după reguli:
 *
 *  a) Comenzile mutate de dispecer pe flotă intră oricum: pe mașina aleasă sau
 *     unde ocolul e cel mai mic.
 *  b) Comenzile mari, de la cea mai îndepărtată: intră pe drumul unei curse pornite
 *     (ocol de cel mult maxDetourBigKm) sau pornesc o mașină liberă.
 *  c) Comenzile mici aflate pe drumul unei curse (ocol de cel mult maxDetourKm) urcă
 *     în mașină, începând cu cel mai mic ocol.
 *  d) Ordinea opririlor se scurtează (2-opt) și fiecare comandă își primește motivul.
 */
final class FleetRoutes
{
    /** „Costul” de a porni încă o mașină, în km. */
    private const START_KM = 50;

    /** @var array<string, Route> mașina → cursa ei, în ordinea din flotă */
    private array $routes = [];

    /** @param list<Route> $routes câte o cursă goală pentru fiecare mașină */
    public function __construct(array $routes, private readonly PlanningRules $rules)
    {
        foreach ($routes as $route) {
            $this->routes[$route->vehicle->id] = $route;
        }
    }

    /**
     * @param list<Assignment> $orders
     *
     * @return list<Route>
     */
    public function build(array $orders): array
    {
        $this->placeManual($orders);
        $this->placeBig($orders);
        $this->pickUpOnTheWay($orders);
        $this->finish();

        return array_values($this->routes);
    }

    /**
     * a)
     *
     * @param list<Assignment> $orders
     */
    private function placeManual(array $orders): void
    {
        foreach ($orders as $order) {
            if (! $order->manual || ! $order->is(Method::Flota)) {
                continue;
            }
            $route = $order->pinnedVehicle !== null
                ? $this->routes[$order->pinnedVehicle]
                : $this->leastDetour($order->order);
            $route?->insert($order, $route->insertion($order->order));
        }
    }

    /** Cursa unde comanda lungește cel mai puțin drumul (dintre cele unde încape, dacă sunt). */
    private function leastDetour(Order $order): ?Route
    {
        $roomy = array_filter($this->routes, static fn (Route $r) => $r->fits($order)) ?: $this->routes;
        usort($roomy, static fn (Route $a, Route $b) => $a->insertion($order)->extraKm <=> $b->insertion($order)->extraKm);

        return $roomy[0] ?? null;
    }

    /**
     * b)
     *
     * @param list<Assignment> $orders
     */
    private function placeBig(array $orders): void
    {
        $big = array_filter($orders, static fn (Assignment $o) => $o->is(Method::Flota) && ! $o->manual);
        usort($big, static fn (Assignment $a, Assignment $b) => $b->km <=> $a->km);

        foreach ($big as $order) {
            $this->placeOneBig($order);
        }
    }

    private function placeOneBig(Assignment $order): void
    {
        $best      = null; // [cursa, locul, costul]
        $blocked   = 'space';
        $minDetour = INF;

        foreach ($this->routes as $route) {
            if (! $route->fits($order->order)) {
                continue;
            }
            $at = $route->insertion($order->order);
            if (! $route->isEmpty() && $at->extraKm > $this->rules->maxDetourBigKm) {
                $minDetour = min($minDetour, $at->extraKm);
                $blocked   = $blocked === 'route' ? 'route' : 'detour';

                continue;
            }
            if ($route->km() + $at->extraKm > $this->rules->maxRouteKm) {
                $blocked = 'route';

                continue;
            }
            // o mașină încă nepornită costă în plus; la egalitate o luăm pe cea mai mare
            $cost = $route->isEmpty() ? $at->extraKm + self::START_KM : $at->extraKm;
            if ($best === null || $cost < $best[2] - 1e-6
                || (abs($cost - $best[2]) <= 1e-6 && $route->capacityM3() > $best[0]->capacityM3())) {
                $best = [$route, $at, $cost];
            }
        }

        if ($best === null) {
            $order->leaveUnplanned($this->whyNotPlaced($order, $blocked, $minDetour));

            return;
        }
        $best[0]->insert($order, $best[1]);
    }

    private function whyNotPlaced(Assignment $order, string $blocked, float $minDetour): string
    {
        $max = $this->rules->maxRouteKm;

        return match (true) {
            2 * $order->km > $max => "Comandă mare la {$order->km} km: dus-întors trece de {$max} km pe zi",
            $blocked === 'route'  => "Comandă mare: ar lungi cursele peste {$max} km pe zi",
            $blocked === 'detour' => 'Comandă mare: nu e pe drumul niciunei curse (ocol de ' . round($minDetour) . ' km) și nu mai e mașină liberă',
            default               => 'Comandă mare: nu mai e loc în mașinile flotei',
        };
    }

    /**
     * c)
     *
     * @param list<Assignment> $orders
     */
    private function pickUpOnTheWay(array $orders): void
    {
        $small = array_values(array_filter($orders, static fn (Assignment $o) => ! $o->big && ! $o->manual));

        while (($best = $this->closestOnTheWay($small)) !== null) {
            [$i, $route, $at] = $best;
            $route->insert($small[$i], $at);
            $small[$i]->pickUpOnTheWay($at->extraKm);
            unset($small[$i]);
        }
    }

    /**
     * Comanda mică cu cel mai mic ocol față de o cursă pornită, în limitele din Setări.
     *
     * @param array<int, Assignment> $small
     *
     * @return array{0: int, 1: Route, 2: Insertion}|null
     */
    private function closestOnTheWay(array $small): ?array
    {
        $best = null;
        foreach ($small as $i => $order) {
            foreach ($this->routes as $route) {
                if ($route->isEmpty() || ! $route->fits($order->order)) {
                    continue;
                }
                $at = $route->insertion($order->order);
                if ($at->extraKm <= $this->rules->maxDetourKm
                    && $route->km() + $at->extraKm <= $this->rules->maxRouteKm
                    && ($best === null || $at->extraKm < $best[2]->extraKm)) {
                    $best = [$i, $route, $at];
                }
            }
        }

        return $best;
    }

    /** d) */
    private function finish(): void
    {
        foreach ($this->routes as $route) {
            $route->optimize();
            $end    = $route->destination();
            $toCity = $end?->order->city;

            foreach ($route->stops() as $i => $order) {
                $order->stopAt($i + 1, match (true) {
                    $order->manual       => 'Mutată manual',
                    $order->isOnTheWay() => "Pe drumul spre {$toCity} · ocol {$order->detour()} km",
                    $order === $end      => "Comandă mare · capătul cursei ({$order->km} km)",
                    default              => "Comandă mare · pe drumul spre {$toCity}",
                });
            }
        }
    }
}
