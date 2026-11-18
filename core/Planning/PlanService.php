<?php

namespace Tms\Planning;

use DateTimeImmutable;
use DomainException;
use Tms\Fleet\FleetRepository;
use Tms\Fleet\Vehicle;
use Tms\Orders\Order;
use Tms\Orders\OrderRepository;
use Tms\Routing\DistanceMatrix;
use Tms\Routing\RoadNetwork;
use Tms\Settings\Settings;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;

/**
 * Planificarea zilei, cu datele din depozitele primite (bază de date sau memorie).
 *
 * Planul de azi = comenzile primite de ieri de la ora limită până azi la ora limită.
 * Ce intră azi după ora limită merge în planul de mâine.
 */
final class PlanService
{
    private ?DayPlan $cache = null;

    public function __construct(
        private readonly OrderRepository $orders,
        private readonly FleetRepository $fleet,
        private readonly SettingsStore $settings,
        private readonly PlanRepository $plans,
        private readonly RoadNetwork $roads,
        private readonly Clock $clock,
    ) {
    }

    // ---------- Setări (o schimbare face planul de azi din nou neconfirmat) ----------

    public function settings(): Settings
    {
        return $this->settings->load();
    }

    public function saveSettings(Settings $settings): void
    {
        $this->settings->save($settings);
        $this->unconfirm();
    }

    public function resetSettings(): void
    {
        $this->settings->reset();
        $this->unconfirm();
    }

    // ---------- Flotă și mutări ----------

    /** @return list<Vehicle> */
    public function fleet(): array
    {
        return $this->fleet->all();
    }

    /** @return array<string, string> nr. comandă → destinație */
    public function moves(): array
    {
        return $this->plans->moves();
    }

    /** Se poate muta o comandă acolo? null sau "" = înapoi la propunerea automată. */
    public function isTarget(mixed $target): bool
    {
        if ($target === null || $target === '') {
            return true;
        }
        $move = is_string($target) ? MoveTarget::parse($target) : null;
        if ($move === null) {
            return false;
        }
        $ids = array_map(static fn (Vehicle $v) => $v->id, $this->fleet());

        return $move->vehicleId === null || in_array($move->vehicleId, $ids, true);
    }

    /** @param list<string> $orders null/"" = revine la propunerea automată */
    public function move(array $orders, ?string $target): void
    {
        foreach ($orders as $number) {
            if ($target === null || $target === '') {
                $this->plans->deleteMove($number);
            } else {
                $this->plans->saveMove($number, $target, $this->clock->now()->format('Y-m-d H:i:s'));
            }
        }
        $this->unconfirm();
    }

    public function clearMoves(): void
    {
        $this->plans->clearMoves();
        $this->unconfirm();
    }

    // ---------- Planul ----------

    /**
     * Distanțele dintre depozit și comenzi: reale, dacă serverul de rutare răspunde.
     *
     * @param list<Order> $orders
     */
    private function distances(Depot $depot, array $orders): DistanceMatrix
    {
        $points = [$depot->point->toArray(), ...array_map(static fn (Order $o) => $o->point->toArray(), $orders)];

        return new DistanceMatrix($this->roads->matrix($points));
    }

    /**
     * Planul de azi (ziua de pe ceas), calculat din comenzi, setări și mutări.
     * Se calculează o dată pe zi; orice schimbare (mutare, setări) îl calculează din nou.
     */
    public function plan(): DayPlan
    {
        $now = $this->clock->now();
        if ($this->cache?->date !== $now->format('Y-m-d')) {
            $this->cache = $this->compute($now);
        }

        return $this->cache;
    }

    private function compute(DateTimeImmutable $now): DayPlan
    {
        $settings    = $this->settings();
        $fleet       = $this->fleet();
        $moves       = $this->moves();
        [$from, $to] = $settings->windowFor($now);

        $orders    = $this->orders->between($from, $to);
        $planner   = new Planner($settings->rules, $fleet, $settings->depot, $this->distances($settings->depot, $orders));
        $date      = $now->format('Y-m-d');
        $confirmed = $this->plans->confirmedAt($date);
        $numbers   = array_map(static fn (Order $o) => $o->number, $orders);

        return new DayPlan(
            date: $date,
            from: $from,
            to: $to,
            settings: $settings,
            fleet: $fleet,
            plan: $planner->compute($orders, $moves, $now),
            tomorrow: $this->orders->between($to, null),
            confirmedAt: $confirmed !== null ? new DateTimeImmutable($confirmed) : null,
            movesCount: count(array_intersect(array_keys($moves), $numbers)),
            now: $now,
        );
    }

    /** Confirmă planul de azi, calculat chiar acum. Aruncă DomainException dacă mai e ceva de rezolvat. */
    public function confirm(): DayPlan
    {
        $this->cache = null;
        $day         = $this->plan();

        $open = count($day->plan->ordersWith(Method::Neplanificat));
        if ($open > 0) {
            throw new DomainException("Mai ai {$open} " . ($open === 1 ? 'comandă neplanificată' : 'comenzi neplanificate') . '. Rezolvă-le înainte de confirmare.');
        }
        $overloaded = array_map(static fn (Trip $t) => $t->vehicle->plate, $day->plan->overloadedTrips());
        if ($overloaded) {
            throw new DomainException(implode(', ', $overloaded) . ' e supraîncărcată. Mută câteva comenzi.');
        }

        $this->snapshot($day->date, $day->plan->orders, $this->clock->now()->format('Y-m-d H:i:s'));
        $this->cache = null;

        return $this->plan();
    }

    /**
     * Salvează ce s-a confirmat pentru fiecare comandă.
     *
     * @param list<PlannedOrder> $orders
     */
    private function snapshot(string $planDate, array $orders, string $confirmedAt): void
    {
        $this->plans->saveSnapshot($planDate, $confirmedAt, array_map(static fn (PlannedOrder $o) => [
            'order_number' => $o->order->number,
            'method'       => $o->method->value,
            'vehicle_id'   => $o->vehicleId,
            'stop'         => $o->stop,
            'reason'       => $o->reason,
        ], $orders));
    }

    /** Orice schimbare face planul de azi din nou neconfirmat. */
    public function unconfirm(): void
    {
        $this->plans->deleteSnapshot($this->clock->now()->format('Y-m-d'));
        $this->cache = null;
    }

    // ---------- Pentru pagina Comenzi ----------

    /**
     * Transportul fiecărei comenzi: din planul de azi (calculat), „mâine”,
     * din planul confirmat al zilei ei sau necunoscut.
     *
     * @param list<string> $numbers
     *
     * @return array<string, OrderTransport>
     */
    public function transportFor(array $numbers): array
    {
        if (! $numbers) {
            return [];
        }
        $day   = $this->plan();
        $known = [];

        foreach ($day->plan->orders as $o) {
            $known[$o->order->number] = OrderTransport::by($o->method, $o->reason);
        }
        foreach ($day->tomorrow as $o) {
            $known[$o->number] = OrderTransport::tomorrow($day->settings->cutoff);
        }

        $missing = array_values(array_diff($numbers, array_keys($known)));
        foreach ($missing ? $this->plans->confirmedTransport($missing) : [] as $number => $confirmed) {
            $method = Method::tryFrom($confirmed['method']);
            if ($method !== null) {
                $known[$number] = OrderTransport::by($method, $confirmed['reason']);
            }
        }

        $out = [];
        foreach ($numbers as $number) {
            $out[$number] = $known[$number] ?? OrderTransport::unknown();
        }

        return $out;
    }

    /**
     * Numerele comenzilor după filtrul din pagina Comenzi (OrderTransport::filters()):
     * o metodă (planul de azi și planurile confirmate) sau „mâine”.
     *
     * @return list<string>
     */
    public function numbersWith(string $filter): array
    {
        $day = $this->plan();

        if ($filter === OrderTransport::TOMORROW) {
            return array_map(static fn (Order $o) => $o->number, $day->tomorrow);
        }
        $method = Method::tryFrom($filter);
        if ($method === null) {
            return [];
        }

        $live      = $day->plan->numbers($method);
        $liveIds   = array_map(static fn (PlannedOrder $o) => $o->order->number, $day->plan->orders);
        $confirmed = $this->plans->confirmedNumbersWithMethod($method->value);

        // pentru comenzile din planul de azi contează calculul de acum, nu confirmarea veche
        return array_values(array_unique([...$live, ...array_diff($confirmed, $liveIds)]));
    }
}
