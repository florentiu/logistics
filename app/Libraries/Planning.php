<?php

namespace App\Libraries;

use CodeIgniter\Database\BaseConnection;
use Config\Database;
use DateTimeImmutable;
use DomainException;

/**
 * Planificarea zilei, cu datele din baza de date.
 *
 * Planul de azi = comenzile primite de ieri de la ora limită până azi la ora limită.
 * Ce intră azi după ora limită merge în planul de mâine.
 */
class Planning
{
    public const DEFAULTS = [
        'cutoff'       => '16:00', // până la ora asta se primesc comenzile pentru planul zilei
        'planningEnd'  => '19:00', // până la ora asta trebuie confirmat planul
        'depot'        => 'Vidrasău',
        'bigKg'        => 150,     // comandă mare de la ... kg
        'bigM3'        => 0.6,     // ... sau de la ... m³ (sau dacă are palet)
        'maxRouteKm'   => 700,     // cursa unei mașini pe zi (dus-întors) nu trece automat de atât
        'maxDetourKm'  => 15,      // coletele mici la cel mult atâția km de drumul mașinii merg cu ea
        'maxDetourBigKm' => 60,    // comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât
        'costPerKm'    => 2.5,
        'rates'        => [
            'innoship' => ['perParcel' => 15, 'perKg' => 0.5],
            'curier'   => ['perParcel' => 13, 'perKg' => 0.7],
        ],
        'smallByZone' => [
            'bucuresti-ilfov'   => 'curier',
            'muntenia'          => 'innoship',
            'oltenia'           => 'innoship',
            'dobrogea'          => 'curier',
            'moldova'           => 'innoship',
            'transilvania'      => 'innoship',
            'banat'             => 'curier',
            'crisana-maramures' => 'curier',
        ],
    ];

    private BaseConnection $db;
    private ?array $cache = null;

    public function __construct(?BaseConnection $db = null)
    {
        $this->db = $db ?? Database::connect();
    }

    // ---------- Date demo ----------

    /** La prima pornire (tabele goale) punem datele demo. */
    public function ensureDemoData(): void
    {
        if ($this->db->table('vehicles')->countAllResults() === 0 || $this->db->table('orders')->countAllResults() === 0) {
            Database::seeder()->call('DemoSeeder');
        }
    }

    // ---------- Setări ----------

    public function settings(): array
    {
        $row   = $this->db->table('settings')->where('name', 'planning')->get()->getRowArray();
        $saved = $row ? (json_decode($row['value'], true) ?: []) : [];

        $settings = array_replace_recursive(self::DEFAULTS, $saved);
        unset($settings['renaniaMaxKm']); // setare veche: planificarea nu mai e pe rază

        return $settings;
    }

    public function saveSettings(array $settings): void
    {
        $this->db->table('settings')->replace(['name' => 'planning', 'value' => json_encode($settings)]);
        $this->unconfirm();
    }

    public function resetSettings(): void
    {
        $this->db->table('settings')->where('name', 'planning')->delete();
        $this->unconfirm();
    }

    /**
     * Verifică setările trimise din pagina Setări.
     *
     * @return array{0: array, 1: array<string, string>} [setări curate, erori pe câmp]
     */
    public function validateSettings(array $in): array
    {
        $errors = [];
        $out    = self::DEFAULTS;

        foreach (['cutoff', 'planningEnd'] as $key) {
            $value = $in[$key] ?? null;
            if (is_string($value) && preg_match('/^([01]\d|2[0-3]):[0-5]\d$/', $value)) {
                $out[$key] = $value;
            } else {
                $errors[$key] = 'Ora nu e validă.';
            }
        }
        if (! isset($errors['cutoff']) && ! isset($errors['planningEnd']) && $out['planningEnd'] <= $out['cutoff']) {
            $errors['planningEnd'] = 'Trebuie să fie după ora limită pentru comenzi.';
        }

        if (in_array($in['depot'] ?? null, DemoData::cityNames(), true)) {
            $out['depot'] = $in['depot'];
        } else {
            $errors['depot'] = 'Alege o localitate din listă.';
        }

        $number = static fn ($v): ?float => is_numeric($v) && (float) $v >= 0 ? (float) $v : null;
        foreach (['bigKg', 'bigM3', 'maxRouteKm', 'maxDetourKm', 'maxDetourBigKm', 'costPerKm'] as $key) {
            $value = $number($in[$key] ?? null);
            if ($value === null) {
                $errors[$key] = 'Trebuie să fie un număr pozitiv.';
            } else {
                $out[$key] = $value;
            }
        }
        foreach (['innoship', 'curier'] as $method) {
            foreach (['perParcel', 'perKg'] as $key) {
                $value = $number($in['rates'][$method][$key] ?? null);
                if ($value === null) {
                    $errors["{$method}.{$key}"] = 'Trebuie să fie un număr pozitiv.';
                } else {
                    $out['rates'][$method][$key] = $value;
                }
            }
        }
        foreach (array_keys(DemoData::ZONES) as $zone) {
            $value = $in['smallByZone'][$zone] ?? null;
            if (in_array($value, ['innoship', 'curier'], true)) {
                $out['smallByZone'][$zone] = $value;
            } else {
                $errors["small:{$zone}"] = 'Alege Innoship sau Curier.';
            }
        }

        return [$out, $errors];
    }

    // ---------- Flotă și mutări ----------

    public function fleet(): array
    {
        $rows = $this->db->table('vehicles')->orderBy('sort')->get()->getResultArray();

        return array_map(static fn ($v) => [
            'id'      => $v['id'],
            'plate'   => $v['plate'],
            'type'    => $v['type'],
            'cargo'   => ['l' => (int) $v['cargo_l'], 'w' => (int) $v['cargo_w'], 'h' => (int) $v['cargo_h']],
            'payload' => (int) $v['payload'],
            'driver'  => $v['driver'],
        ], $rows);
    }

    /** @return array<string, string> nr. comandă → destinație */
    public function moves(): array
    {
        $rows = $this->db->table('order_moves')->get()->getResultArray();

        return array_column($rows, 'target', 'order_number');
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
        $table = $this->db->table('order_moves');
        foreach ($orders as $number) {
            if ($target === null || $target === '') {
                $table->where('order_number', $number)->delete();
            } else {
                $table->replace(['order_number' => $number, 'target' => $target, 'moved_at' => date('Y-m-d H:i:s')]);
            }
        }
        $this->unconfirm();
    }

    public function clearMoves(): void
    {
        $this->db->table('order_moves')->truncate();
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

    private function ordersBetween(string $from, ?string $to): array
    {
        $query = $this->db->table('orders')->where('received_at >=', $from);
        if ($to !== null) {
            $query->where('received_at <', $to);
        }

        return $query->orderBy('received_at')->get()->getResultArray();
    }

    /** Planul de azi, calculat din comenzi + setări + mutări. */
    public function plan(?DateTimeImmutable $now = null): array
    {
        if ($this->cache !== null && $now === null) {
            return $this->cache;
        }
        $now ??= new DateTimeImmutable();
        $this->ensureDemoData();

        $settings  = $this->settings();
        $fleet     = $this->fleet();
        $moves     = $this->moves();
        [$from, $to] = $this->window($now, $settings);

        $plan     = (new Planner($settings, $fleet))->compute($this->ordersBetween($from, $to), $moves, $now);
        $tomorrow = array_map(static fn ($row) => Planner::base($row, $now), $this->ordersBetween($to, null));
        $planDate = $now->format('Y-m-d');
        $confirm  = $this->db->table('plans')->where('plan_date', $planDate)->get()->getRowArray();
        $ids      = array_column($plan['orders'], 'id');

        return $this->cache = [
            'planDate'    => $planDate,
            'window'      => ['from' => $from, 'to' => $to],
            'settings'    => $settings,
            'fleet'       => $fleet,
            'zones'       => DemoData::ZONES,
            'confirmedAt' => $confirm ? date(DATE_ATOM, strtotime($confirm['confirmed_at'])) : null,
            'movesCount'  => count(array_intersect(array_keys($moves), $ids)),
            ...$plan,
            'tomorrow' => $tomorrow,
        ];
    }

    /** Confirmă planul de azi. Aruncă DomainException dacă mai e ceva de rezolvat. */
    public function confirm(): array
    {
        $plan = $this->plan(new DateTimeImmutable());

        $open = $plan['totals']['neplanificat']['count'];
        if ($open > 0) {
            throw new DomainException("Mai ai {$open} " . ($open === 1 ? 'comandă neplanificată' : 'comenzi neplanificate') . '. Rezolvă-le înainte de confirmare.');
        }
        $overloaded = array_column(array_filter($plan['vehicles'], static fn ($v) => $v['overKg'] || $v['overM3']), 'plate');
        if ($overloaded) {
            throw new DomainException(implode(', ', $overloaded) . ' e supraîncărcată. Mută câteva comenzi.');
        }

        $this->snapshot($plan['planDate'], $plan['orders'], date('Y-m-d H:i:s'));
        $this->cache = null;

        return $this->plan(new DateTimeImmutable());
    }

    /** Salvează ce s-a confirmat pentru fiecare comandă. */
    public function snapshot(string $planDate, array $orders, string $confirmedAt): void
    {
        $this->db->transStart();
        $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
        $this->db->table('plans')->replace(['plan_date' => $planDate, 'confirmed_at' => $confirmedAt]);

        $items = array_map(static fn ($o) => [
            'plan_date'    => $planDate,
            'order_number' => $o['id'],
            'method'       => $o['method'],
            'vehicle_id'   => $o['vehicleId'],
            'stop'         => $o['stop'],
            'reason'       => $o['reason'],
        ], $orders);
        foreach (array_chunk($items, 100) as $chunk) {
            $this->db->table('plan_items')->insertBatch($chunk);
        }
        $this->db->transComplete();
    }

    /** Orice schimbare face planul de azi din nou neconfirmat. */
    public function unconfirm(): void
    {
        $planDate = date('Y-m-d');
        $this->db->table('plan_items')->where('plan_date', $planDate)->delete();
        $this->db->table('plans')->where('plan_date', $planDate)->delete();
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
            $rows = $this->db->table('plan_items')->whereIn('order_number', $missing)->get()->getResultArray();
            foreach ($rows as $row) {
                $result[$row['order_number']] = ['method' => $row['method'], 'reason' => $row['reason']];
            }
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
        $confirmed = array_column(
            $this->db->table('plan_items')->select('order_number')->where('method', $method)->get()->getResultArray(),
            'order_number',
        );

        // pentru comenzile din planul de azi contează calculul de acum, nu confirmarea veche
        return array_values(array_unique([...$live, ...array_diff($confirmed, $liveIds)]));
    }

    // ---------- Istoric demo ----------

    /** Planul unei zile trecute, confirmat (pentru datele demo). */
    public function confirmPastDay(DateTimeImmutable $day): void
    {
        $settings     = $this->settings();
        [$from, $to]  = $this->window($day, $settings);
        $plan         = (new Planner($settings, $this->fleet()))->compute($this->ordersBetween($from, $to), [], $day);

        // ce a rămas neplanificat, dispecerul a trimis prin Innoship
        $orders = array_map(static fn ($o) => $o['method'] === 'neplanificat'
            ? ['method' => 'innoship', 'reason' => 'Mutată manual'] + $o
            : $o, $plan['orders']);

        [$h, $m] = array_map('intval', explode(':', $settings['planningEnd']));
        $this->snapshot($day->format('Y-m-d'), $orders, $day->setTime($h, $m)->modify('-20 minutes')->format('Y-m-d H:i:s'));
    }
}
