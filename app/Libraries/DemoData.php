<?php

namespace App\Libraries;

use App\Models\OrderModel;
use DateTimeImmutable;

/**
 * Date demo pentru TMS: comenzi generate pentru ultimele zile.
 * Mai târziu comenzile vin din magazinul online (prin integrare); clasa asta dispare atunci.
 *
 * Localitățile sunt aceleași ca în src/tms/demo-data.js.
 */
class DemoData
{
    /** Depozitul implicit (până îl alegi în Setări). */
    public const DEFAULT_DEPOT = 'București';

    public const ZONES = [
        'bucuresti-ilfov'   => 'București-Ilfov',
        'muntenia'          => 'Muntenia',
        'oltenia'           => 'Oltenia',
        'dobrogea'          => 'Dobrogea',
        'moldova'           => 'Moldova',
        'transilvania'      => 'Transilvania',
        'banat'             => 'Banat',
        'crisana-maramures' => 'Crișana-Maramureș',
    ];

    /** [localitate, județ, zonă, lat, lng] */
    private const CITIES = [
        ['București', 'B', 'bucuresti-ilfov', 44.4268, 26.1025],
        ['Voluntari', 'IF', 'bucuresti-ilfov', 44.4925, 26.1914],
        ['Otopeni', 'IF', 'bucuresti-ilfov', 44.55, 26.07],
        ['Ploiești', 'PH', 'muntenia', 44.9419, 26.0225],
        ['Pitești', 'AG', 'muntenia', 44.8565, 24.8692],
        ['Târgoviște', 'DB', 'muntenia', 44.9254, 25.4567],
        ['Buzău', 'BZ', 'muntenia', 45.15, 26.8333],
        ['Giurgiu', 'GR', 'muntenia', 43.9037, 25.9699],
        ['Slobozia', 'IL', 'muntenia', 44.5639, 27.3661],
        ['Craiova', 'DJ', 'oltenia', 44.3302, 23.7949],
        ['Râmnicu Vâlcea', 'VL', 'oltenia', 45.0997, 24.3693],
        ['Târgu Jiu', 'GJ', 'oltenia', 45.035, 23.2747],
        ['Slatina', 'OT', 'oltenia', 44.4297, 24.3644],
        ['Constanța', 'CT', 'dobrogea', 44.1598, 28.6348],
        ['Tulcea', 'TL', 'dobrogea', 45.1716, 28.7914],
        ['Mangalia', 'CT', 'dobrogea', 43.8167, 28.5833],
        ['Iași', 'IS', 'moldova', 47.1585, 27.6014],
        ['Bacău', 'BC', 'moldova', 46.567, 26.9146],
        ['Suceava', 'SV', 'moldova', 47.6514, 26.2556],
        ['Galați', 'GL', 'moldova', 45.4353, 28.008],
        ['Focșani', 'VN', 'moldova', 45.6967, 27.1844],
        ['Târgu Mureș', 'MS', 'transilvania', 46.5425, 24.5575],
        ['Reghin', 'MS', 'transilvania', 46.7756, 24.7083],
        ['Sighișoara', 'MS', 'transilvania', 46.2197, 24.7964],
        ['Luduș', 'MS', 'transilvania', 46.4778, 24.0961],
        ['Târnăveni', 'MS', 'transilvania', 46.3306, 24.27],
        ['Cluj-Napoca', 'CJ', 'transilvania', 46.7712, 23.6236],
        ['Bistrița', 'BN', 'transilvania', 47.1333, 24.4833],
        ['Brașov', 'BV', 'transilvania', 45.6427, 25.5887],
        ['Sibiu', 'SB', 'transilvania', 45.7983, 24.1256],
        ['Alba Iulia', 'AB', 'transilvania', 46.0733, 23.5805],
        ['Miercurea Ciuc', 'HR', 'transilvania', 46.3594, 25.8017],
        ['Odorheiu Secuiesc', 'HR', 'transilvania', 46.305, 25.2967],
        ['Sfântu Gheorghe', 'CV', 'transilvania', 45.8636, 25.7875],
        ['Timișoara', 'TM', 'banat', 45.7489, 21.2087],
        ['Arad', 'AR', 'banat', 46.1866, 21.3123],
        ['Reșița', 'CS', 'banat', 45.3008, 21.8892],
        ['Oradea', 'BH', 'crisana-maramures', 47.0465, 21.9189],
        ['Baia Mare', 'MM', 'crisana-maramures', 47.6567, 23.585],
        ['Satu Mare', 'SM', 'crisana-maramures', 47.79, 22.89],
    ];

    /**
     * Produsele demo, după tipul cutiei (lungime×lățime): cod NC, denumire, unitate de măsură
     * (UN/ECE: PR = pereche, H87 = bucată), bucăți în cutie, preț unitar fără TVA (lei).
     * Datele reale vin din comandă / ERP.
     */
    private const PRODUCTS = [
        '60x40x35'  => ['cn' => '64041100', 'name' => 'Încălțăminte sport', 'unit' => 'PR', 'perBox' => 8, 'price' => 120],
        '60x40x40'  => ['cn' => '61091000', 'name' => 'Tricouri din bumbac', 'unit' => 'H87', 'perBox' => 30, 'price' => 32],
        '40x30x30'  => ['cn' => '48201030', 'name' => 'Caiete', 'unit' => 'H87', 'perBox' => 40, 'price' => 20],
        '50x40x30'  => ['cn' => '63026000', 'name' => 'Prosoape din bumbac', 'unit' => 'H87', 'perBox' => 10, 'price' => 75],
        'palet'     => ['cn' => '64041100', 'name' => 'Încălțăminte sport', 'unit' => 'PR', 'perBox' => 80, 'price' => 120],
    ];

    private const STREETS = ['Str. Industriei', 'Bd. Republicii', 'Str. Gării', 'Calea Victoriei', 'Str. Fabricii', 'Bd. Independenței', 'Str. Depozitelor', 'Șos. Națională', 'Str. Libertății', 'Str. Morii'];

    private const CLIENT_A = ['Alfa', 'Nord', 'Delta', 'Carpați', 'Dunărea', 'Orizont', 'Prima', 'Central', 'Vest', 'Est', 'Siret', 'Olt'];
    private const CLIENT_B = ['Distribuție', 'Market', 'Trading', 'Construct', 'Horeca', 'Logistic', 'Comerț', 'Grup'];

    /**
     * Cutiile demo: [lungime, lățime, înălțime (cm), kg minim, kg maxim].
     * Ușoare, dar ocupă loc.
     */
    private const BOXES = [
        [60, 40, 35, 8, 12], // încălțăminte (8 perechi)
        [60, 40, 40, 5, 9],  // tricouri
        [40, 30, 30, 2, 5],  // caiete
        [50, 40, 30, 2, 4],  // prosoape
    ];

    /**
     * Comenzile din ultimele $days zile, până acum, între 07:30 și 18:30.
     * Aceeași zi dă mereu aceleași comenzi.
     *
     * @return list<array<string, mixed>>
     */
    public static function orders(int $days = 7, ?DateTimeImmutable $now = null): array
    {
        $now ??= new DateTimeImmutable();
        $rows = [];

        for ($d = $days - 1; $d >= 0; $d--) {
            $day = $now->setTime(0, 0)->modify("-{$d} days");
            mt_srand(crc32($day->format('Y-m-d')));

            $minutes = [];
            for ($i = mt_rand(50, 70); $i > 0; $i--) {
                $minutes[] = mt_rand(7 * 60 + 30, 18 * 60 + 30);
            }
            sort($minutes);

            foreach ($minutes as $m) {
                $at = $day->setTime(intdiv($m, 60), $m % 60);
                if ($at > $now) {
                    break;
                }
                $rows[] = self::order($at);
            }
        }

        foreach ($rows as $i => &$row) {
            $row['number'] = OrderModel::NUMBER_PREFIX . (30001 + $i);
        }

        return $rows;
    }

    /** Dubele flotei proprii (demo). Spațiul de încărcare în cm. */
    public const FLEET = [
        ['id' => 'v1', 'plate' => 'B 01 TMS', 'type' => 'Dubă', 'cargo_l' => 430, 'cargo_w' => 175, 'cargo_h' => 190, 'payload' => 1200, 'driver' => 'Andrei Popa', 'sort' => 1],
        ['id' => 'v2', 'plate' => 'B 02 TMS', 'type' => 'Dubă', 'cargo_l' => 430, 'cargo_w' => 175, 'cargo_h' => 190, 'payload' => 1200, 'driver' => 'Mihai Ionescu', 'sort' => 2],
        ['id' => 'v3', 'plate' => 'B 03 TMS', 'type' => 'Dubă', 'cargo_l' => 430, 'cargo_w' => 175, 'cargo_h' => 190, 'payload' => 1200, 'driver' => 'Vasile Stan', 'sort' => 3],
    ];

    /** @return array{name: string, county: string, zone: string, lat: float, lng: float}|null */
    public static function city(string $name): ?array
    {
        foreach (self::CITIES as [$city, $county, $zone, $lat, $lng]) {
            if ($city === $name) {
                return ['name' => $city, 'county' => $county, 'zone' => $zone, 'lat' => $lat, 'lng' => $lng];
            }
        }

        return null;
    }

    /** Depozitul: localitatea din Setări sau, dacă nu o găsim, cea implicită. */
    public static function depot(?string $name): array
    {
        return self::city((string) $name) ?? self::city(self::DEFAULT_DEPOT);
    }

    /** @return list<string> */
    public static function cityNames(): array
    {
        return array_column(self::CITIES, 0);
    }

    /** Denumirile județelor, după indicativ. */
    public const COUNTY_NAMES = [
        'AB' => 'Alba', 'AR' => 'Arad', 'AG' => 'Argeș', 'BC' => 'Bacău', 'BH' => 'Bihor', 'BN' => 'Bistrița-Năsăud',
        'BT' => 'Botoșani', 'BV' => 'Brașov', 'BR' => 'Brăila', 'BZ' => 'Buzău', 'CS' => 'Caraș-Severin', 'CL' => 'Călărași',
        'CJ' => 'Cluj', 'CT' => 'Constanța', 'CV' => 'Covasna', 'DB' => 'Dâmbovița', 'DJ' => 'Dolj', 'GL' => 'Galați',
        'GR' => 'Giurgiu', 'GJ' => 'Gorj', 'HR' => 'Harghita', 'HD' => 'Hunedoara', 'IL' => 'Ialomița', 'IS' => 'Iași',
        'IF' => 'Ilfov', 'MM' => 'Maramureș', 'MH' => 'Mehedinți', 'B' => 'București', 'MS' => 'Mureș', 'NT' => 'Neamț',
        'OT' => 'Olt', 'PH' => 'Prahova', 'SM' => 'Satu Mare', 'SJ' => 'Sălaj', 'SB' => 'Sibiu', 'SV' => 'Suceava',
        'TR' => 'Teleorman', 'TM' => 'Timiș', 'TL' => 'Tulcea', 'VS' => 'Vaslui', 'VL' => 'Vâlcea', 'VN' => 'Vrancea',
    ];

    /** Produsul dintr-o cutie (demo: după dimensiuni). */
    public static function productFor(array $package): array
    {
        $type = $package['l'] >= 120 ? 'palet' : "{$package['l']}x{$package['w']}x{$package['h']}";

        return self::PRODUCTS[$type] ?? self::PRODUCTS['60x40x40'];
    }

    /**
     * Liniile de marfă ale comenzii (pentru e-Transport), din cutiile ei.
     *
     * @return list<array{cn: string, name: string, qty: float, unit: string, netKg: float, grossKg: float, valueLei: float}>
     */
    public static function lines(array $packages): array
    {
        $lines = [];
        foreach ($packages as $p) {
            $product = self::productFor($p);
            $key     = $product['cn'] . $product['name'];

            $lines[$key] ??= ['cn' => $product['cn'], 'name' => $product['name'], 'qty' => 0, 'unit' => $product['unit'], 'netKg' => 0.0, 'grossKg' => 0.0, 'valueLei' => 0.0];
            $lines[$key]['qty'] += $product['perBox'];
            $lines[$key]['grossKg'] += $p['kg'];
            $lines[$key]['netKg'] += round($p['kg'] * 0.9, 2);
            $lines[$key]['valueLei'] += $product['perBox'] * $product['price'];
        }

        return array_values($lines);
    }

    /** CUI demo, mereu același pentru același client, cu cifră de control validă. */
    public static function demoCui(string $client): string
    {
        $base = (string) (1000000 + crc32($client) % 8999999);
        $key  = '753217532';
        $sum  = 0;
        foreach (str_split(str_pad($base, 9, '0', STR_PAD_LEFT)) as $i => $digit) {
            $sum += (int) $digit * (int) $key[$i];
        }
        $control = ($sum * 10) % 11;

        return $base . ($control === 10 ? 0 : $control);
    }

    /** O comandă la ora dată (fără număr). */
    public static function order(DateTimeImmutable $at): array
    {
        $rand = static fn (): float => mt_rand() / mt_getrandmax();
        $pick = static fn (array $list) => $list[mt_rand(0, count($list) - 1)];

        // 40% aproape de depozit (cel mult ~180 km pe drum), restul din toată țara
        $depot  = self::city(self::DEFAULT_DEPOT);
        $near   = $rand() < 0.4;
        $cities = array_values(array_filter(self::CITIES, static fn ($c) => $c[0] !== $depot['name']
            && (Planner::estimateKm($depot, ['lat' => $c[3], 'lng' => $c[4]]) <= 180) === $near));
        [$city, $county, $zone, $lat, $lng] = $pick($cities);

        $box = static function () use ($pick): array {
            [$l, $w, $h, $min, $max] = $pick(self::BOXES);

            return ['l' => $l, 'w' => $w, 'h' => $h, 'kg' => mt_rand($min, $max)];
        };

        $packages = [];
        $kind     = $rand();
        if ($kind < 0.08) {
            // comandă mare pe palet: 1–2 europaleți cu cutii (ușori)
            for ($i = mt_rand(1, 2); $i > 0; $i--) {
                $packages[] = ['l' => 120, 'w' => 80, 'h' => mt_rand(12, 18) * 10, 'kg' => mt_rand(12, 25) * 10];
            }
        } elseif ($kind < 0.22) {
            // comandă mare: 8–20 de cutii
            for ($i = mt_rand(8, 20); $i > 0; $i--) {
                $packages[] = $box();
            }
        } else {
            // comandă mică: 1–3 cutii
            for ($i = mt_rand(1, 3); $i > 0; $i--) {
                $packages[] = $box();
            }
        }

        $client = $pick(self::CLIENT_A) . ' ' . $pick(self::CLIENT_B) . ' SRL';

        return [
            'received_at' => $at->format('Y-m-d H:i:s'),
            'client'      => $client,
            'client_cui'  => self::demoCui($client),
            'street'      => $pick(self::STREETS),
            'street_no'   => (string) mt_rand(1, 180),
            'postal_code' => null,
            'lines'       => json_encode(self::lines($packages), JSON_UNESCAPED_UNICODE),
            'city'        => $city,
            'county'      => $county,
            'zone'        => $zone,
            'lat'         => round($lat + ($rand() - 0.5) * 0.06, 4),
            'lng'         => round($lng + ($rand() - 0.5) * 0.08, 4),
            'parcels'     => count($packages),
            'weight_kg'   => array_sum(array_column($packages, 'kg')),
            'volume_m3'   => round(array_sum(array_map(static fn ($p) => $p['l'] * $p['w'] * $p['h'], $packages)) / 1e6, 3),
            'packages'    => json_encode($packages),
        ];
    }
}
