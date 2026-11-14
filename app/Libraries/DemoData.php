<?php

namespace App\Libraries;

use DateTimeImmutable;

/**
 * Date demo pentru TMS: comenzi generate pentru ultimele zile.
 * Mai târziu comenzile vin de pe renania.ro; clasa asta dispare atunci.
 *
 * Localitățile sunt aceleași ca în src/tms/demo-data.js.
 */
class DemoData
{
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
        ['Vidrasău', 'MS', 'transilvania', 46.47, 24.405], // depozitul Renania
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

    private const CLIENT_A = ['Alfa', 'Nord', 'Delta', 'Carpați', 'Dunărea', 'Orizont', 'Prima', 'Central', 'Vest', 'Est', 'Siret', 'Olt'];
    private const CLIENT_B = ['Distribuție', 'Market', 'Trading', 'Construct', 'Horeca', 'Logistic', 'Comerț', 'Grup'];

    /** [lungime, lățime, înălțime (cm), kg minim, kg maxim] */
    private const BOXES = [
        [40, 30, 30, 3, 8],
        [60, 40, 40, 8, 18],
        [80, 60, 50, 15, 30],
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
            $row['number'] = 'R-' . (30001 + $i);
        }

        return $rows;
    }

    /** Mașinile Renania (demo). Spațiul de încărcare în cm, sarcina utilă în kg. */
    public const FLEET = [
        ['id' => 'v1', 'plate' => 'MS 01 RNN', 'type' => 'Dubă', 'cargo_l' => 430, 'cargo_w' => 175, 'cargo_h' => 190, 'payload' => 1200, 'driver' => 'Andrei Popa', 'sort' => 1],
        ['id' => 'v2', 'plate' => 'MS 02 RNN', 'type' => 'Dubă', 'cargo_l' => 430, 'cargo_w' => 175, 'cargo_h' => 190, 'payload' => 1200, 'driver' => 'Mihai Ionescu', 'sort' => 2],
        ['id' => 'v3', 'plate' => 'MS 10 RNN', 'type' => 'Camion 7,5 t', 'cargo_l' => 620, 'cargo_w' => 245, 'cargo_h' => 240, 'payload' => 3000, 'driver' => 'Vasile Stan', 'sort' => 3],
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

    /** @return list<string> */
    public static function cityNames(): array
    {
        return array_column(self::CITIES, 0);
    }

    /** O comandă la ora dată (fără număr). */
    public static function order(DateTimeImmutable $at): array
    {
        $rand = static fn (): float => mt_rand() / mt_getrandmax();
        $pick = static fn (array $list) => $list[mt_rand(0, count($list) - 1)];

        // 40% din Transilvania (aproape de depozit), restul din toată țara
        $near   = $rand() < 0.4;
        $cities = array_values(array_filter(self::CITIES, static fn ($c) => $c[0] !== 'Vidrasău' && ($c[2] === 'transilvania') === $near));
        [$city, $county, $zone, $lat, $lng] = $pick($cities);

        $packages = [];
        if ($rand() < 0.2) {
            // comandă mare: 1–3 europaleți
            for ($i = mt_rand(1, 3); $i > 0; $i--) {
                $packages[] = ['l' => 120, 'w' => 80, 'h' => mt_rand(10, 16) * 10, 'kg' => mt_rand(15, 45) * 10];
            }
        } else {
            // comandă mică: 1–4 cutii
            for ($i = mt_rand(1, 4); $i > 0; $i--) {
                [$l, $w, $h, $min, $max] = $pick(self::BOXES);
                $packages[] = ['l' => $l, 'w' => $w, 'h' => $h, 'kg' => mt_rand($min, $max)];
            }
        }

        return [
            'received_at' => $at->format('Y-m-d H:i:s'),
            'client'      => $pick(self::CLIENT_A) . ' ' . $pick(self::CLIENT_B) . ' SRL',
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
