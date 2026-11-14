<?php

namespace App\Libraries;

use DateTimeImmutable;

/**
 * Regulile de planificare (doar calcul, fără bază de date).
 *
 * Planificarea se face pe trasee, nu pe regiuni:
 *  1. Comenzile mari formează cursele mașinilor Renania. Cea mai îndepărtată deschide
 *     o cursă (ex. spre București); celelalte comenzi mari intră pe o cursă dacă sunt
 *     pe drum (ocol de cel mult maxDetourBigKm), altfel pornesc altă mașină.
 *  2. Comenzile mici aflate pe drum (ocol de cel mult maxDetourKm) merg cu mașina,
 *     nu prin curier.
 *  3. Restul comenzilor mici merg prin Innoship sau curier, după zonă.
 *  4. Ordinea opririlor se optimizează (2-opt), ca drumul să fie cât mai scurt.
 *
 * Distanțele sunt estimate: linie dreaptă × 1,2.
 */
class Planner
{
    public const METHODS = [
        'neplanificat' => 'Neplanificate',
        'renania'      => 'Mașina Renania',
        'innoship'     => 'Innoship',
        'curier'       => 'Curier',
    ];

    public const METHOD_ONE = [
        'neplanificat' => 'Neplanificat',
        'renania'      => 'Mașina Renania',
        'innoship'     => 'Innoship',
        'curier'       => 'Curier',
    ];

    private const ROAD_FACTOR   = 1.2;  // drumul real e cam cu 20% mai lung decât linia dreaptă
    private const USABLE_VOLUME = 0.85; // o mașină nu se umple niciodată 100% din volum
    private const START_KM      = 50;   // „costul” de a porni încă o mașină

    /** @var array{name: string, lat: float, lng: float} */
    private array $depot;

    /** @var array<string, array<string, mixed>> comenzile planului, după număr */
    private array $orders = [];

    /**
     * @param array<string, mixed>       $settings
     * @param list<array<string, mixed>> $fleet    mașini: id, plate, type, cargo{l,w,h}, payload, driver
     */
    public function __construct(private readonly array $settings, private readonly array $fleet)
    {
        $city        = DemoData::city($settings['depot']) ?? DemoData::city('Vidrasău');
        $this->depot = ['name' => $city['name'], 'lat' => $city['lat'], 'lng' => $city['lng']];
    }

    public static function distanceKm(array $a, array $b): float
    {
        $rad  = M_PI / 180;
        $dLat = ($b['lat'] - $a['lat']) * $rad;
        $dLng = ($b['lng'] - $a['lng']) * $rad;
        $h    = sin($dLat / 2) ** 2 + cos($a['lat'] * $rad) * cos($b['lat'] * $rad) * sin($dLng / 2) ** 2;

        return 2 * 6371 * asin(sqrt($h)) * self::ROAD_FACTOR;
    }

    /** Comanda din baza de date, cu totaluri și eticheta de oră. */
    public static function base(array $row, DateTimeImmutable $now): array
    {
        $packages = is_array($row['packages']) ? $row['packages'] : json_decode($row['packages'], true);
        $day      = substr($row['received_at'], 0, 10);
        $prefix   = match ($day) {
            $now->format('Y-m-d')                    => '',
            $now->modify('-1 day')->format('Y-m-d') => 'ieri ',
            default                                  => date('d.m', strtotime($day)) . ' ',
        };

        return [
            'id'         => $row['number'],
            'receivedAt' => $row['received_at'],
            'time'       => $prefix . substr($row['received_at'], 11, 5),
            'client'     => $row['client'],
            'city'       => $row['city'],
            'county'     => $row['county'],
            'zone'       => $row['zone'],
            'lat'        => (float) $row['lat'],
            'lng'        => (float) $row['lng'],
            'packages'   => $packages,
            'kg'         => (float) array_sum(array_column($packages, 'kg')),
            'm3'         => array_sum(array_map(static fn ($p) => $p['l'] * $p['w'] * $p['h'], $packages)) / 1e6,
            'parcels'    => count($packages),
            'hasPallet'  => (bool) array_filter($packages, static fn ($p) => $p['l'] >= 120 && $p['w'] >= 80),
        ];
    }

    /** Cât ar costa comanda prin curierul zonei. */
    private function courierCost(array $o): float
    {
        $rate = $this->settings['rates'][$this->settings['smallByZone'][$o['zone']] ?? 'innoship'];

        return $rate['perParcel'] * $o['parcels'] + $rate['perKg'] * $o['kg'];
    }

    /**
     * @param list<array<string, mixed>> $rows  comenzile planului (din baza de date)
     * @param array<string, string>      $moves nr. comandă → destinație aleasă de dispecer
     */
    public function compute(array $rows, array $moves, DateTimeImmutable $now): array
    {
        $s            = $this->settings;
        $this->orders = [];

        // 1. Propunerea de pornire: mari → Renania, mici → curierul zonei
        foreach ($rows as $row) {
            $o    = self::base($row, $now);
            $move = $moves[$o['id']] ?? null;

            $o += [
                'km'            => (int) round(self::distanceKm($this->depot, $o)),
                'big'           => $o['kg'] >= $s['bigKg'] || $o['m3'] >= $s['bigM3'] || $o['hasPallet'],
                'manual'        => $move !== null,
                'vehicleId'     => null,
                'pinnedVehicle' => null,
                'stop'          => null,
                'onTheWay'      => false, // comandă mică luată de mașină pentru că e pe drum
                'detour'        => null,  // km în plus pentru ea
                'cost'          => 0,
            ];

            if ($move !== null) {
                $pinned             = str_starts_with($move, 'vehicle:') ? substr($move, 8) : null;
                $o['method']        = $pinned !== null ? 'renania' : $move;
                $o['pinnedVehicle'] = $pinned !== null && $this->hasVehicle($pinned) ? $pinned : null;
                $o['reason']        = 'Mutată manual';
            } elseif ($o['big']) {
                $o['method'] = 'renania';
                $o['reason'] = 'Comandă mare';
            } else {
                $o['method'] = $s['smallByZone'][$o['zone']] ?? 'innoship';
                $o['reason'] = 'Comandă mică, nu e pe drumul mașinii · ' . (DemoData::ZONES[$o['zone']] ?? $o['zone']) . ' → ' . self::METHOD_ONE[$o['method']];
            }

            $this->orders[$o['id']] = $o;
        }

        // 2. Cursele mașinilor
        $vehicles = $this->buildRoutes();

        // 3. Costuri pentru curieri și cât economisim cu coletele luate pe drum
        $saved = 0.0;
        foreach ($this->orders as &$o) {
            $rate = $s['rates'][$o['method']] ?? null;
            if ($rate) {
                $o['cost'] = $rate['perParcel'] * $o['parcels'] + $rate['perKg'] * $o['kg'];
            }
            if ($o['onTheWay']) {
                $saved += $this->courierCost($o);
            }
        }
        unset($o);

        // 4. Totaluri
        $totals = [];
        foreach (array_keys(self::METHODS) as $method) {
            $list            = array_filter($this->orders, static fn ($o) => $o['method'] === $method);
            $totals[$method] = [
                'count'   => count($list),
                'kg'      => array_sum(array_column($list, 'kg')),
                'm3'      => array_sum(array_column($list, 'm3')),
                'parcels' => array_sum(array_column($list, 'parcels')),
                'cost'    => $method === 'renania'
                    ? array_sum(array_column($vehicles, 'cost'))
                    : array_sum(array_column($list, 'cost')),
            ];
        }

        $byZone = [];
        foreach (DemoData::ZONES as $id => $name) {
            $list = array_filter($this->orders, static fn ($o) => $o['zone'] === $id);
            $row  = ['id' => $id, 'name' => $name, 'total' => count($list)];
            foreach (array_keys(self::METHODS) as $method) {
                $row[$method] = count(array_filter($list, static fn ($o) => $o['method'] === $method));
            }
            $byZone[] = $row;
        }

        foreach ($vehicles as &$v) {
            $v['orders'] = array_map(fn ($n) => $this->orders[$n], $v['orders']);
        }
        unset($v);

        $onTheWay = array_filter($this->orders, static fn ($o) => $o['onTheWay']);

        return [
            'depot'    => $this->depot,
            'orders'   => array_values($this->orders),
            'vehicles' => $vehicles,
            'totals'   => $totals,
            'byZone'   => $byZone,
            'onTheWay' => ['count' => count($onTheWay), 'saved' => round($saved)],
        ];
    }

    private function hasVehicle(string $id): bool
    {
        return in_array($id, array_column($this->fleet, 'id'), true);
    }

    // ---------- Trasee ----------

    /** Lungimea unui traseu: depozit → opriri în ordine → depozit. */
    private function routeKm(array $seq): float
    {
        $km   = 0.0;
        $here = $this->depot;
        foreach ($seq as $n) {
            $km += self::distanceKm($here, $this->orders[$n]);
            $here = $this->orders[$n];
        }

        return $seq ? $km + self::distanceKm($here, $this->depot) : 0.0;
    }

    /**
     * Cel mai bun loc în traseu pentru o comandă.
     *
     * @return array{0: float, 1: int} [km în plus, poziția]
     */
    private function insertion(array $seq, string $n): array
    {
        $o    = $this->orders[$n];
        $best = [INF, 0];
        $last = count($seq);
        for ($p = 0; $p <= $last; $p++) {
            $a     = $p === 0 ? $this->depot : $this->orders[$seq[$p - 1]];
            $b     = $p === $last ? $this->depot : $this->orders[$seq[$p]];
            $delta = self::distanceKm($a, $o) + self::distanceKm($o, $b) - self::distanceKm($a, $b);
            if ($delta < $best[0]) {
                $best = [$delta, $p];
            }
        }

        return $best;
    }

    /** Îmbunătățește ordinea opririlor (2-opt): inversează bucăți cât timp drumul scade. */
    private function twoOpt(array $seq): array
    {
        $n        = count($seq);
        $improved = $n > 2;
        while ($improved) {
            $improved = false;
            $current  = $this->routeKm($seq);
            for ($i = 0; $i < $n - 1; $i++) {
                for ($k = $i + 1; $k < $n; $k++) {
                    $candidate = [...array_slice($seq, 0, $i), ...array_reverse(array_slice($seq, $i, $k - $i + 1)), ...array_slice($seq, $k + 1)];
                    $km        = $this->routeKm($candidate);
                    if ($km < $current - 0.01) {
                        $seq      = $candidate;
                        $current  = $km;
                        $improved = true;
                    }
                }
            }
        }

        return $seq;
    }

    private function buildRoutes(): array
    {
        $s         = $this->settings;
        $maxRoute     = (float) $s['maxRouteKm'];
        $maxDetour    = (float) $s['maxDetourKm'];
        $maxDetourBig = (float) $s['maxDetourBigKm'];

        $routes = [];
        foreach ($this->fleet as $v) {
            $capacity        = $v['cargo']['l'] * $v['cargo']['w'] * $v['cargo']['h'] / 1e6;
            $routes[$v['id']] = ['seq' => [], 'kg' => 0.0, 'm3' => 0.0, 'km' => 0.0, 'payload' => $v['payload'], 'capacityM3' => $capacity, 'usableM3' => $capacity * self::USABLE_VOLUME];
        }

        $fits   = static fn (array $r, array $o): bool => $r['kg'] + $o['kg'] <= $r['payload'] && $r['m3'] + $o['m3'] <= $r['usableM3'];
        $insert = function (string $vid, string $n, int $pos) use (&$routes): void {
            array_splice($routes[$vid]['seq'], $pos, 0, [$n]);
            $routes[$vid]['kg'] += $this->orders[$n]['kg'];
            $routes[$vid]['m3'] += $this->orders[$n]['m3'];
            $routes[$vid]['km']                = $this->routeKm($routes[$vid]['seq']);
            $this->orders[$n]['vehicleId'] = $vid;
        };

        // a) Mutate manual pe Renania: intră oricum (pe mașina aleasă sau unde e ocolul cel mai mic)
        foreach ($this->orders as $n => $o) {
            if ($o['method'] !== 'renania' || ! $o['manual']) {
                continue;
            }
            $vid = $o['pinnedVehicle'];
            if ($vid === null) {
                $roomy = array_filter(array_keys($routes), static fn ($id) => $fits($routes[$id], $o)) ?: array_keys($routes);
                usort($roomy, fn ($a, $b) => $this->insertion($routes[$a]['seq'], $n)[0] <=> $this->insertion($routes[$b]['seq'], $n)[0]);
                $vid = $roomy[0] ?? null;
            }
            if ($vid !== null) {
                $insert($vid, $n, $this->insertion($routes[$vid]['seq'], $n)[1]);
            }
        }

        // b) Comenzile mari, de la cea mai îndepărtată: intră pe drumul unei curse pornite
        //    (fără ocol mare) sau pornesc o mașină liberă
        $big = array_keys(array_filter($this->orders, static fn ($o) => $o['method'] === 'renania' && ! $o['manual']));
        usort($big, fn ($a, $b) => $this->orders[$b]['km'] <=> $this->orders[$a]['km']);

        foreach ($big as $n) {
            $o         = $this->orders[$n];
            $choice    = null; // [cost, vid, pos]
            $why       = 'space';
            $minDetour = INF;

            foreach ($routes as $vid => $r) {
                if (! $fits($r, $o)) {
                    continue;
                }
                [$delta, $pos] = $this->insertion($r['seq'], $n);
                if ($r['seq'] && $delta > $maxDetourBig) {
                    $minDetour = min($minDetour, $delta);
                    $why       = $why === 'route' ? 'route' : 'detour';

                    continue;
                }
                if ($r['km'] + $delta > $maxRoute) {
                    $why = 'route';

                    continue;
                }
                // o mașină încă nepornită costă în plus; la egalitate o luăm pe cea mai mare
                $cost = $r['seq'] ? $delta : $delta + self::START_KM;
                if ($choice === null || $cost < $choice[0] - 1e-6
                    || (abs($cost - $choice[0]) <= 1e-6 && $r['payload'] > $routes[$choice[1]]['payload'])) {
                    $choice = [$cost, $vid, $pos];
                }
            }

            if ($choice === null) {
                $this->orders[$n]['method'] = 'neplanificat';
                $this->orders[$n]['reason'] = match (true) {
                    2 * $o['km'] > $maxRoute => "Comandă mare la {$o['km']} km: dus-întors trece de {$s['maxRouteKm']} km pe zi",
                    $why === 'route'         => "Comandă mare: ar lungi cursele peste {$s['maxRouteKm']} km pe zi",
                    $why === 'detour'        => 'Comandă mare: nu e pe drumul niciunei curse (ocol de ' . round($minDetour) . ' km) și nu mai e mașină liberă',
                    default                  => 'Comandă mare: nu mai e loc în mașinile Renania',
                };

                continue;
            }
            $insert($choice[1], $n, $choice[2]);
        }

        // c) Comenzile mici aflate pe drumul unei curse, începând cu cel mai mic ocol
        $small = array_keys(array_filter($this->orders, static fn ($o) => ! $o['big'] && ! $o['manual']));
        while (true) {
            $best = null; // [delta, vid, pos, index]
            foreach ($small as $i => $n) {
                $o = $this->orders[$n];
                foreach ($routes as $vid => $r) {
                    if (! $r['seq'] || ! $fits($r, $o)) {
                        continue;
                    }
                    [$delta, $pos] = $this->insertion($r['seq'], $n);
                    if ($delta <= $maxDetour && $r['km'] + $delta <= $maxRoute && ($best === null || $delta < $best[0])) {
                        $best = [$delta, $vid, $pos, $i];
                    }
                }
            }
            if ($best === null) {
                break;
            }
            [$delta, $vid, $pos, $i] = $best;
            $n = $small[$i];
            unset($small[$i]);
            $insert($vid, $n, $pos);
            $this->orders[$n]['method']   = 'renania';
            $this->orders[$n]['onTheWay'] = true;
            $this->orders[$n]['detour']   = (int) round($delta);
        }

        // d) Ordinea finală a opririlor + motive
        $result = [];
        foreach ($this->fleet as $v) {
            $r   = $routes[$v['id']];
            $seq = $this->twoOpt($r['seq']);
            $km  = (int) round($this->routeKm($seq));

            $destination = null;
            foreach ($seq as $i => $n) {
                $this->orders[$n]['stop'] = $i + 1;
                if ($destination === null || $this->orders[$n]['km'] > $this->orders[$destination]['km']) {
                    $destination = $n;
                }
            }
            $toCity = $destination !== null ? $this->orders[$destination]['city'] : null;

            foreach ($seq as $n) {
                $o = &$this->orders[$n];
                if ($o['manual']) {
                    $o['reason'] = 'Mutată manual';
                } elseif ($o['onTheWay']) {
                    $o['reason'] = "Pe drumul spre {$toCity} · ocol {$o['detour']} km";
                } elseif ($n === $destination) {
                    $o['reason'] = "Comandă mare · capătul cursei ({$o['km']} km)";
                } else {
                    $o['reason'] = "Comandă mare · pe drumul spre {$toCity}";
                }
                unset($o);
            }

            $result[] = $v + [
                'orders'      => $seq,
                'destination' => $toCity,
                'kg'          => $r['kg'],
                'm3'          => $r['m3'],
                'capacityM3'  => $r['capacityM3'],
                'km'          => $km,
                'cost'        => $km * $s['costPerKm'],
                'overKg'      => $r['kg'] > $v['payload'],
                'overM3'      => $r['m3'] > $r['usableM3'],
                'overKm'      => $km > $maxRoute,
            ];
        }

        return $result;
    }
}
