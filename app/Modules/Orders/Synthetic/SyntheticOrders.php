<?php

namespace App\Modules\Orders\Synthetic;

use App\Synthetic\Catalog;
use App\Synthetic\Cui;
use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Random\Randomizer;
use Tms\Geo\Locations;

/**
 * Comenzi sintetice, cum le-ar trimite ERP-ul: în zilele lucrătoare câteva zeci, mai
 * multe la prânz, puține în weekend; clienți care revin (un portofoliu fix al firmei,
 * cu CUI valid), colete sau paleți, iar pe fiecare comandă produsele din catalog (codul
 * lor pentru culegere și codul NC pentru e-Transport). Greutățile și volumele coletelor se potrivesc cu ale mărfurilor.
 *
 * Programul unei zile e mereu același pentru aceeași firmă: o zi completată în mai
 * multe rulări iese la fel ca una completată dintr-odată. Numerele continuă după cea
 * mai mare comandă existentă.
 */
final class SyntheticOrders implements SyntheticSource
{
    private const PREFIX = 'CMD-';

    private const FIRST_NUMBER = 10001;

    /** Câte comenzi pe zi, după ziua săptămânii (1 = luni). */
    private const PER_DAY = [1 => [56, 72], 2 => [50, 66], 3 => [50, 66], 4 => [48, 64], 5 => [52, 70], 6 => [12, 20], 7 => [3, 8]];

    /** Cât din comenzi pleacă în fiecare zonă (din 100). */
    private const ZONE_SHARE = ['transilvania' => 26, 'muntenia' => 22, 'moldova' => 11, 'oltenia' => 11, 'bucuresti-ilfov' => 10, 'banat' => 8, 'crisana-maramures' => 8, 'dobrogea' => 4];

    private const CLIENTS = 80;

    private const CLIENT_NAME = ['Nord', 'Prima', 'Carpați', 'Alfa', 'Delta', 'Olt', 'Dunărea', 'Central', 'Est', 'Vest', 'Siret', 'Orizont', 'Mureș', 'Arieș', 'Bega', 'Someș', 'Codru', 'Lotus'];

    private const CLIENT_KIND = ['Horeca', 'Trading', 'Grup', 'Construct', 'Market', 'Comerț', 'Distribuție', 'Retail'];

    private const STREETS = ['Str. Republicii', 'Bd. Independenței', 'Str. Gării', 'Calea Victoriei', 'Str. Morii', 'Bd. Unirii', 'Str. Libertății', 'Str. Fabricii', 'Șos. Industriilor', 'Str. Depozitelor', 'Str. Mihai Eminescu', 'Str. Avram Iancu', 'Str. Florilor', 'Bd. Mihai Viteazu'];


    /** Cutiile (cm) și cât cântăresc, de la–până la (kg). */
    private const BOXES = [[[40, 30, 30], 2, 6], [[60, 40, 35], 5, 12], [[60, 40, 40], 6, 14], [[80, 60, 50], 10, 22]];

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function receive(Timeline $timeline): ?string
    {
        $last  = $this->db->table('orders')->max('received_at');
        $after = $last !== null && new DateTimeImmutable((string) $last) > $timeline->from ? new DateTimeImmutable((string) $last) : $timeline->from;
        $next    = $this->nextNumber();
        $clients = self::clients($timeline);
        $rows    = [];

        foreach ($timeline->days() as $day) {
            foreach ($this->schedule($timeline, $day) as $index => $at) {
                if ($at > $after && $at <= $timeline->until) {
                    $rows[] = ['number' => self::PREFIX . $next++] + $this->order($timeline->random('order|' . $day->format('Y-m-d') . "|{$index}"), $clients, $at);
                }
            }
        }
        foreach (array_chunk($rows, 200) as $chunk) {
            $this->db->table('orders')->insert($chunk);
        }

        return $rows === [] ? null : sprintf('Comenzi: %d noi, %s – %s', count($rows), $rows[0]['number'], end($rows)['number']);
    }

    public function operate(Timeline $timeline): ?string
    {
        return null;
    }

    /**
     * Orele la care intră comenzile zilei, în ordine: între 07:00 și 21:00, cele mai
     * multe pe la 14:00.
     *
     * @return list<DateTimeImmutable>
     */
    private function schedule(Timeline $timeline, DateTimeImmutable $day): array
    {
        $random = $timeline->random('orders|' . $day->format('Y-m-d'));
        [$min, $max] = self::PER_DAY[(int) $day->format('N')];
        $minutes = [];
        for ($i = $random->getInt($min, $max); $i > 0; $i--) {
            $minutes[] = 7 * 60 + $random->getInt(0, 420) + $random->getInt(0, 420);
        }
        sort($minutes);

        return array_map(static fn (int $m) => $day->setTime(intdiv($m, 60), $m % 60), $minutes);
    }

    /**
     * @param list<array{name: string, cui: string, street: string, number: string, city: array{0: string, 1: string, 2: string, 3: float, 4: float}}> $clients
     *
     * @return array<string, mixed> rândul tabelei orders, fără număr
     */
    private function order(Randomizer $random, array $clients, DateTimeImmutable $at): array
    {
        $client = $clients[$random->getInt(0, count($clients) - 1)];

        $packages = $this->packages($random);
        $kg       = array_sum(array_column($packages, 'kg'));
        $m3       = array_sum(array_map(static fn (array $p) => $p['l'] * $p['w'] * $p['h'] / 1e6, $packages));

        return [
            'received_at' => $at->format('Y-m-d H:i:s'),
            'client'      => $client['name'],
            'client_cui'  => $client['cui'],
            'street'      => $client['street'],
            'street_no'   => $client['number'],
            'postal_code' => null,
            'city'        => $client['city'][0],
            'county'      => $client['city'][1],
            'zone'        => $client['city'][2],
            'lat'         => $client['city'][3],
            'lng'         => $client['city'][4],
            'parcels'     => count($packages),
            'weight_kg'   => $kg,
            'volume_m3'   => round($m3, 3),
            'packages'    => json_encode($packages),
            'lines'       => json_encode($this->lines($random, $kg)),
        ];
    }

    /**
     * Coletele: de obicei câteva cutii, uneori o comandă mai mare, rar paleți.
     *
     * @return list<array{l: int, w: int, h: int, kg: int}>
     */
    private function packages(Randomizer $random): array
    {
        $kind = $random->getInt(1, 100);
        if ($kind > 92) {
            return array_map(static fn () => ['l' => 120, 'w' => 80, 'h' => $random->getInt(90, 160), 'kg' => $random->getInt(120, 420)], range(1, $random->getInt(1, 2)));
        }

        $packages = [];
        for ($i = $kind > 62 ? $random->getInt(4, 12) : $random->getInt(1, 3); $i > 0; $i--) {
            [[$l, $w, $h], $min, $max] = self::BOXES[$random->getInt(0, count(self::BOXES) - 1)];
            $packages[] = ['l' => $l, 'w' => $w, 'h' => $h, 'kg' => $random->getInt($min, $max)];
        }

        return $packages;
    }

    /**
     * Mărfurile comenzii (1–3 produse din catalog), cu greutatea brută împărțită între
     * ele: codul produsului (SKU, pentru culegere) și ce cere e-Transport.
     *
     * @return list<array{sku: string, cn: string, name: string, qty: int, unit: string, netKg: float, grossKg: float, valueLei: int}>
     */
    private function lines(Randomizer $random, int|float $grossKg): array
    {
        $products = array_slice($random->shuffleArray(Catalog::PRODUCTS), 0, $random->getInt(1, 3));
        $shares   = array_map(static fn () => $random->getInt(1, 10), $products);
        $lines    = [];
        foreach ($products as $i => $product) {
            $gross   = round($grossKg * $shares[$i] / array_sum($shares), 1);
            $net     = round($gross / 1.08, 1);
            $qty     = max(1, (int) round($net / $product['kg']));
            $lines[] = ['sku' => $product['sku'], 'cn' => $product['cn'], 'name' => $product['name'], 'qty' => $qty, 'unit' => $product['etUnit'], 'netKg' => $net, 'grossKg' => $gross, 'valueLei' => (int) round($qty * $product['lei'])];
        }

        return $lines;
    }

    /**
     * Clienții firmei: aceiași la fiecare rulare, ca o comandă nouă să vină adesea de la
     * un client care a mai comandat.
     *
     * @return list<array{name: string, cui: string, street: string, number: string, city: array{0: string, 1: string, 2: string, 3: float, 4: float}}>
     */
    private static function clients(Timeline $timeline): array
    {
        $random  = $timeline->random('clients');
        $byZone  = [];
        foreach (Locations::CITIES as $city) {
            $byZone[$city[2]][] = $city;
        }
        $clients = [];
        $names   = [];
        while (count($clients) < self::CLIENTS) {
            $name = self::CLIENT_NAME[$random->getInt(0, count(self::CLIENT_NAME) - 1)] . ' ' . self::CLIENT_KIND[$random->getInt(0, count(self::CLIENT_KIND) - 1)] . ' SRL';
            if (isset($names[$name])) {
                continue;
            }
            $names[$name] = true;
            $zone         = self::pick($random, self::ZONE_SHARE);
            $clients[]    = [
                'name'   => $name,
                'cui'    => Cui::random($random),
                'street' => self::STREETS[$random->getInt(0, count(self::STREETS) - 1)],
                'number' => (string) $random->getInt(1, 220),
                'city'   => $byZone[$zone][$random->getInt(0, count($byZone[$zone]) - 1)],
            ];
        }

        return $clients;
    }

    /** Numărul următoarei comenzi: după cel mai mare număr de forma CMD-…. */
    private function nextNumber(): int
    {
        $numbers = $this->db->table('orders')->where('number', 'like', self::PREFIX . '%')->pluck('number');
        $max     = self::FIRST_NUMBER - 1;
        foreach ($numbers as $number) {
            $digits = substr((string) $number, strlen(self::PREFIX));
            if (ctype_digit($digits)) {
                $max = max($max, (int) $digits);
            }
        }

        return $max + 1;
    }

    /** @param array<string, int> $shares cheie → pondere */
    private static function pick(Randomizer $random, array $shares): string
    {
        $roll = $random->getInt(1, array_sum($shares));
        foreach ($shares as $key => $share) {
            if (($roll -= $share) <= 0) {
                return $key;
            }
        }

        return array_key_last($shares);
    }
}
