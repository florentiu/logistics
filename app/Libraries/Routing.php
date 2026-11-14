<?php

namespace App\Libraries;

use CodeIgniter\Database\BaseConnection;
use Config\Database;
use Config\Services;
use Throwable;

/**
 * Distanțe și drumuri reale, de la serverul nostru de rutare (OSRM local:
 * npm run routing:setup, apoi docker compose up -d osrm).
 *
 * Adresa serverului: .env → routing.osrmUrl (implicit http://localhost:5050).
 * Rezultatele se păstrează în baza de date. Dacă serverul nu răspunde,
 * metodele întorc null, iar planificarea folosește estimări.
 */
class Routing
{
    private string $baseUrl;
    private BaseConnection $db;

    public function __construct(?string $baseUrl = null, ?BaseConnection $db = null)
    {
        $this->baseUrl = rtrim($baseUrl ?? (string) env('routing.osrmUrl', 'http://localhost:5050'), '/');
        $this->db      = $db ?? Database::connect();
    }

    /** Cheia unui punct: "lat,lng" cu 5 zecimale (~1 m). */
    public static function key(array $point): string
    {
        return sprintf('%.5f,%.5f', $point['lat'], $point['lng']);
    }

    /**
     * Distanțele (km) și duratele (minute) între toate punctele.
     *
     * @param list<array{lat: float, lng: float}> $points
     *
     * @return array{km: array<string, array<string, float>>, min: array<string, array<string, float>>}|null
     */
    public function matrix(array $points): ?array
    {
        $keys   = array_values(array_unique(array_map(self::key(...), $points)));
        $result = ['km' => [], 'min' => []];
        if (count($keys) < 2) {
            return $result;
        }

        $rows = $this->db->table('road_distances')
            ->whereIn('from_key', $keys)
            ->whereIn('to_key', $keys)
            ->get()->getResultArray();
        foreach ($rows as $row) {
            $result['km'][$row['from_key']][$row['to_key']]  = (float) $row['km'];
            $result['min'][$row['from_key']][$row['to_key']] = (float) $row['minutes'];
        }
        if (count($rows) >= count($keys) * (count($keys) - 1)) {
            return $result;
        }

        // Lipsește ceva: cerem toată matricea (pentru câteva sute de puncte durează milisecunde)
        $coords = implode(';', array_map(static function (string $key): string {
            [$lat, $lng] = explode(',', $key);

            return "{$lng},{$lat}";
        }, $keys));
        $data = $this->get("/table/v1/driving/{$coords}?annotations=distance,duration");
        if (($data['code'] ?? null) !== 'Ok') {
            return null;
        }

        $batch = [];
        foreach ($keys as $i => $from) {
            foreach ($keys as $j => $to) {
                $meters  = $data['distances'][$i][$j] ?? null;
                $seconds = $data['durations'][$i][$j] ?? null;
                if ($i === $j || $meters === null || $seconds === null) {
                    continue;
                }
                $result['km'][$from][$to]  = $meters / 1000;
                $result['min'][$from][$to] = $seconds / 60;
                $batch[]                   = ['from_key' => $from, 'to_key' => $to, 'km' => $meters / 1000, 'minutes' => $seconds / 60];
            }
        }

        $this->db->transStart();
        $this->db->table('road_distances')->whereIn('from_key', $keys)->whereIn('to_key', $keys)->delete();
        foreach (array_chunk($batch, 300) as $chunk) {
            $this->db->table('road_distances')->insertBatch($chunk);
        }
        $this->db->transComplete();

        return $result;
    }

    /**
     * Drumul real printre puncte, în ordine.
     *
     * @param list<array{lat: float, lng: float}> $points
     *
     * @return array{coords: list<array{0: float, 1: float}>, km: float, minutes: float}|null
     */
    public function route(array $points): ?array
    {
        $coords = implode(';', array_map(static fn ($p) => sprintf('%.5f,%.5f', $p['lng'], $p['lat']), $points));
        $hash   = sha1($coords);

        $cached = $this->db->table('road_routes')->where('route_key', $hash)->get()->getRowArray();
        if ($cached) {
            return ['coords' => json_decode($cached['geometry'], true), 'km' => (float) $cached['km'], 'minutes' => (float) $cached['minutes']];
        }

        $data = $this->get("/route/v1/driving/{$coords}?overview=full&geometries=geojson");
        if (($data['code'] ?? null) !== 'Ok') {
            return null;
        }

        $route = $data['routes'][0];
        $value = [
            'coords'  => self::simplify(array_map(static fn ($c) => [round($c[1], 5), round($c[0], 5)], $route['geometry']['coordinates'])),
            'km'      => round($route['distance'] / 1000, 1),
            'minutes' => round($route['duration'] / 60),
        ];
        $this->db->table('road_routes')->replace([
            'route_key'  => $hash,
            'km'         => $value['km'],
            'minutes'    => $value['minutes'],
            'geometry'   => json_encode($value['coords']),
            'created_at' => date('Y-m-d H:i:s'),
        ]);

        return $value;
    }

    /**
     * Mai puține puncte pe drum, aceeași formă (Douglas-Peucker, toleranță ~10 m).
     *
     * @param list<array{0: float, 1: float}> $points [lat, lng]
     */
    public static function simplify(array $points, float $tolerance = 0.0001): array
    {
        $count = count($points);
        if ($count < 3) {
            return $points;
        }

        $keep  = array_fill(0, $count, false);
        $keep[0] = $keep[$count - 1] = true;
        $stack = [[0, $count - 1]];

        while ($stack) {
            [$first, $last] = array_pop($stack);
            [$ay, $ax]      = $points[$first];
            [$by, $bx]      = $points[$last];
            $dx             = $bx - $ax;
            $dy             = $by - $ay;
            $length         = sqrt($dx * $dx + $dy * $dy);

            $index = null;
            $max   = $tolerance;
            for ($i = $first + 1; $i < $last; $i++) {
                [$py, $px] = $points[$i];
                // capetele în același loc (cursă dus-întors): distanța până la acel punct
                $distance = $length < 1e-9
                    ? sqrt(($px - $ax) ** 2 + ($py - $ay) ** 2)
                    : abs($dy * $px - $dx * $py + $bx * $ay - $by * $ax) / $length;
                if ($distance > $max) {
                    $max   = $distance;
                    $index = $i;
                }
            }
            if ($index !== null) {
                $keep[$index] = true;
                $stack[]      = [$first, $index];
                $stack[]      = [$index, $last];
            }
        }

        return array_values(array_filter($points, static fn ($i) => $keep[$i], ARRAY_FILTER_USE_KEY));
    }

    private function get(string $path): ?array
    {
        try {
            $response = Services::curlrequest(['timeout' => 20, 'connect_timeout' => 2, 'http_errors' => false], null, null, false)
                ->get($this->baseUrl . $path);

            return $response->getStatusCode() === 200 ? json_decode($response->getBody(), true) : null;
        } catch (Throwable) {
            return null;
        }
    }
}
