<?php

namespace Tms\Planning;

use DateTimeImmutable;
use DomainException;
use Tms\Fleet\FleetRepository;
use Tms\Geo\Locations;
use Tms\Orders\OrderRepository;
use Tms\Routing\RoadNetwork;
use Tms\Shared\Clock;

/**
 * Planificarea zilei, cu datele din depozitele primite (bază de date sau memorie).
 *
 * Planul de azi = comenzile primite de ieri de la ora limită până azi la ora limită.
 * Ce intră azi după ora limită merge în planul de mâine.
 */
final class PlanService
{
    private ?array $cache = null;

    public function __construct(
        private readonly OrderRepository $orders,
        private readonly FleetRepository $fleet,
        private readonly SettingsRepository $settings,
        private readonly PlanRepository $plans,
        private readonly RoadNetwork $roads,
        private readonly Clock $clock,
    ) {
    }

    // ---------- Setări ----------

    public function settings(): array
    {
        return Settings::withDefaults($this->settings->load());
    }

    public function saveSettings(array $settings): void
    {
        $this->settings->save($settings);
        $this->unconfirm();
    }

    /** Schimbă doar logo-ul (fără să atingă restul setărilor sau confirmarea planului). */
    public function setLogo(string $file): void
    {
        $saved = $this->settings->load();

        $saved['company']['logoFile']    = $file;
        $saved['company']['logoVersion'] = $file === '' ? 0 : $this->clock->now()->getTimestamp();
        $this->settings->save($saved);
        $this->cache = null;
    }

    public function resetSettings(): void
    {
        $this->settings->delete();
        $this->unconfirm();
    }

    /**
     * Verifică setările trimise din pagina Setări.
     *
     * @return array{0: array, 1: array<string, string>} [setări curate, erori pe câmp]
     */
    public function validateSettings(array $in): array
    {
        return Settings::validate($in, $this->settings());
    }

    // ---------- Flotă și mutări ----------

    public function fleet(): array
    {
        return $this->fleet->all();
    }

    /** @return array<string, string> nr. comandă → destinație */
    public function moves(): array
    {
        return $this->plans->moves();
    }

    public function isTarget(mixed $target): bool
    {
        if ($target === null || $target === '') {
            return true;
        }
        if (! is_string($target)) {
            return false;
        }
        if (str_starts_with($target, 'vehicle:')) {
            return in_array(substr($target, 8), array_column($this->fleet(), 'id'), true);
        }

        return array_key_exists($target, Planner::METHODS);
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

    /** [început, sfârșit) pentru planul zilei $day */
    public function window(DateTimeImmutable $day, array $settings): array
    {
        [$h, $m] = array_map('intval', explode(':', $settings['cutoff']));
        $to      = $day->setTime($h, $m);

        return [$to->modify('-1 day')->format('Y-m-d H:i:s'), $to->format('Y-m-d H:i:s')];
    }

    /** Distanțele reale între depozit și comenzi (null dacă serverul de rutare nu răspunde). */
    private function roadMatrix(array $settings, array $rows): ?array
    {
        $depot  = Depot::locate($settings['depot']);
        $points = [$depot, ...array_map(static fn ($r) => ['lat' => (float) $r['lat'], 'lng' => (float) $r['lng']], $rows)];

        return $this->roads->matrix($points);
    }

    /** Planul zilei (azi, dacă $now lipsește), calculat din comenzi + setări + mutări. */
    public function plan(?DateTimeImmutable $now = null): array
    {
        if ($this->cache !== null && $now === null) {
            return $this->cache;
        }
        $now ??= $this->clock->now();

        $settings  = $this->settings();
        $fleet     = $this->fleet();
        $moves     = $this->moves();
        [$from, $to] = $this->window($now, $settings);

        $rows      = $this->orders->between($from, $to);
        $plan      = (new Planner($settings, $fleet, $this->roadMatrix($settings, $rows)))->compute($rows, $moves, $now);
        $tomorrow  = array_map(static fn ($row) => Planner::base($row, $now), $this->orders->between($to, null));
        $planDate  = $now->format('Y-m-d');
        $confirmed = $this->plans->confirmedAt($planDate);
        $ids       = array_column($plan['orders'], 'id');

        return $this->cache = [
            'planDate'    => $planDate,
            'window'      => ['from' => $from, 'to' => $to],
            'settings'    => $settings,
            'fleet'       => $fleet,
            'zones'       => Locations::ZONES,
            'confirmedAt' => $confirmed !== null ? date(DATE_ATOM, strtotime($confirmed)) : null,
            'movesCount'  => count(array_intersect(array_keys($moves), $ids)),
            ...$plan,
            'tomorrow' => $tomorrow,
        ];
    }

    /** Confirmă planul de azi. Aruncă DomainException dacă mai e ceva de rezolvat. */
    public function confirm(): array
    {
        $plan = $this->plan($this->clock->now());

        $open = $plan['totals']['neplanificat']['count'];
        if ($open > 0) {
            throw new DomainException("Mai ai {$open} " . ($open === 1 ? 'comandă neplanificată' : 'comenzi neplanificate') . '. Rezolvă-le înainte de confirmare.');
        }
        $overloaded = array_column(array_filter($plan['vehicles'], static fn ($v) => $v['overM3']), 'plate');
        if ($overloaded) {
            throw new DomainException(implode(', ', $overloaded) . ' e supraîncărcată. Mută câteva comenzi.');
        }

        $this->snapshot($plan['planDate'], $plan['orders'], $this->clock->now()->format('Y-m-d H:i:s'));
        $this->cache = null;

        return $this->plan($this->clock->now());
    }

    /** Salvează ce s-a confirmat pentru fiecare comandă. */
    public function snapshot(string $planDate, array $orders, string $confirmedAt): void
    {
        $this->plans->saveSnapshot($planDate, $confirmedAt, array_map(static fn ($o) => [
            'order_number' => $o['id'],
            'method'       => $o['method'],
            'vehicle_id'   => $o['vehicleId'],
            'stop'         => $o['stop'],
            'reason'       => $o['reason'],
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
     * sau din planul confirmat al zilei ei.
     *
     * @param list<string> $numbers
     *
     * @return array<string, array{method: ?string, reason: string}>
     */
    public function transportFor(array $numbers): array
    {
        if (! $numbers) {
            return [];
        }
        $plan   = $this->plan();
        $result = [];

        foreach ($plan['orders'] as $o) {
            $result[$o['id']] = ['method' => $o['method'], 'reason' => $o['reason']];
        }
        foreach ($plan['tomorrow'] as $o) {
            $result[$o['id']] = ['method' => 'maine', 'reason' => "Intrată după {$plan['settings']['cutoff']} → planul de mâine"];
        }

        $missing = array_values(array_diff($numbers, array_keys($result)));
        if ($missing) {
            $result = $this->plans->confirmedTransport($missing) + $result;
        }

        $out = [];
        foreach ($numbers as $n) {
            $out[$n] = $result[$n] ?? ['method' => null, 'reason' => 'Planul zilei nu a fost confirmat'];
        }

        return $out;
    }

    /** Numerele comenzilor cu metoda dată (planul de azi, mâine și planurile confirmate). */
    public function numbersWithMethod(string $method): array
    {
        $plan = $this->plan();

        if ($method === 'maine') {
            return array_column($plan['tomorrow'], 'id');
        }

        $live      = array_column(array_filter($plan['orders'], static fn ($o) => $o['method'] === $method), 'id');
        $liveIds   = array_column($plan['orders'], 'id');
        $confirmed = $this->plans->confirmedNumbersWithMethod($method);

        // pentru comenzile din planul de azi contează calculul de acum, nu confirmarea veche
        return array_values(array_unique([...$live, ...array_diff($confirmed, $liveIds)]));
    }

    // ---------- Istoric demo ----------

    /** Planul unei zile trecute, confirmat (pentru datele demo). */
    public function confirmPastDay(DateTimeImmutable $day): void
    {
        $settings     = $this->settings();
        [$from, $to]  = $this->window($day, $settings);
        $rows         = $this->orders->between($from, $to);
        $plan         = (new Planner($settings, $this->fleet(), $this->roadMatrix($settings, $rows)))->compute($rows, [], $day);

        // ce a rămas neplanificat, dispecerul a trimis prin platforma de curierat
        $orders = array_map(static fn ($o) => $o['method'] === 'neplanificat'
            ? ['method' => 'platforma', 'reason' => 'Mutată manual'] + $o
            : $o, $plan['orders']);

        [$h, $m] = array_map('intval', explode(':', $settings['planningEnd']));
        $this->snapshot($day->format('Y-m-d'), $orders, $day->setTime($h, $m)->modify('-20 minutes')->format('Y-m-d H:i:s'));
    }
}
