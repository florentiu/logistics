<?php

namespace Tms\Planning;

use DateTimeImmutable;
use DomainException;
use Tms\Fleet\FleetRepository;
use Tms\Fleet\Vehicle;
use Tms\History\Action;
use Tms\History\History;
use Tms\Orders\Order;
use Tms\Orders\OrderRepository;
use Tms\Routing\DistanceMatrix;
use Tms\Routing\RoadNetwork;
use Tms\Settings\Depot;
use Tms\Settings\Settings;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;
use Tms\Transport\Method;

/**
 * Planul de azi și ce face dispecerul cu el: îl calculează, mută comenzi, îl
 * confirmă. Orice schimbare (mutări, setări) îl face din nou neconfirmat. Mutările
 * și confirmarea rămân în istoric (cine, când, de unde → unde).
 *
 * Planul de azi = comenzile primite de ieri de la ora limită până azi la ora limită.
 * Ce intră azi după ora limită merge în planul de mâine. Unde pleacă o comandă
 * oarecare (pagina Comenzi) spune TransportLookup.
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
        private readonly History $history,
        /** @var iterable<PlanObserver> cine află când se confirmă planul (modulele înscrise) */
        private readonly iterable $observers = [],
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

    /** @return array<string, MoveTarget> nr. comandă → unde a mutat-o dispecerul */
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
        if ($move->carrierId !== null) {
            return $this->settings()->rules->carriers->find($move->carrierId) !== null;
        }
        $ids = array_map(static fn (Vehicle $v) => $v->id, $this->fleet());

        return $move->vehicleId === null || in_array($move->vehicleId, $ids, true);
    }

    /**
     * @param list<string> $orders
     * @param ?MoveTarget  $target null = înapoi la propunerea automată
     */
    public function move(array $orders, ?MoveTarget $target): void
    {
        $before = $this->plans->moves();
        foreach ($orders as $number) {
            $from = $before[$number] ?? null;
            if ((string) $from === (string) $target) {
                continue; // e deja acolo
            }
            if ($target === null) {
                $this->plans->deleteMove($number);
            } else {
                $this->plans->saveMove($number, $target, $this->clock->now());
            }
            $this->history->record(Action::PlanMove, $number, [
                'from'       => $from !== null ? (string) $from : null,
                'from_label' => $this->describe($from),
                'to'         => $target !== null ? (string) $target : null,
                'to_label'   => $this->describe($target),
            ]);
        }
        $this->unconfirm();
    }

    public function clearMoves(): void
    {
        $count = count($this->plans->moves());
        $this->plans->clearMoves();
        if ($count > 0) {
            $this->history->record(Action::PlanMovesCleared, $this->clock->now()->format('Y-m-d'), ['count' => $count]);
        }
        $this->unconfirm();
    }

    /** Unde e o comandă, pentru oameni: „Propunerea automată”, „Curier”, „Mașina B 01 TMS”. */
    private function describe(?MoveTarget $target): string
    {
        if ($target === null) {
            return 'Propunerea automată';
        }
        if ($target->carrierId !== null) {
            return $this->settings()->rules->carriers->get($target->carrierId)->name;
        }
        if ($target->vehicleId === null) {
            return $target->method === Method::Flota ? $target->method->title() : $target->method->label();
        }
        foreach ($this->fleet() as $vehicle) {
            if ($vehicle->id === $target->vehicleId) {
                return 'Mașina ' . $vehicle->plate;
            }
        }

        return 'Mașina ' . $target->vehicleId; // scoasă între timp din flotă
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
        $date    = $now->format('Y-m-d');
        $numbers = array_map(static fn (Order $o) => $o->number, $orders);

        return new DayPlan(
            date: $date,
            from: $from,
            to: $to,
            settings: $settings,
            fleet: $fleet,
            plan: $planner->compute($orders, $moves, $now),
            tomorrow: $this->orders->between($to, null),
            confirmedAt: $this->plans->confirmedAt($date),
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

        $this->plans->saveSnapshot($day->date, $this->clock->now(), $day->plan->orders);
        $this->history->record(Action::PlanConfirmed, $day->date, [
            'orders' => count($day->plan->orders),
            'trips'  => count(array_filter($day->plan->trips, static fn (Trip $t) => ! $t->isEmpty())),
        ]);
        $this->cache = null;

        $confirmed = $this->plan();
        foreach ($this->observers as $observer) {
            $observer->confirmed($confirmed);
        }

        return $confirmed;
    }

    /** Orice schimbare face planul de azi din nou neconfirmat. */
    public function unconfirm(): void
    {
        $this->plans->deleteSnapshot($this->clock->now()->format('Y-m-d'));
        $this->cache = null;
    }
}
