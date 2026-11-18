<?php

namespace Tms\Routing;

use Tms\Shared\Clock;

/**
 * Distanțe și drumuri reale, de la serverul nostru de rutare (OSRM local:
 * npm run routing:setup, apoi docker compose up -d osrm).
 *
 * Adresa serverului vine din configurare (în app: .env → routing.osrmUrl).
 * Rezultatele se păstrează în RoadCache. Dacă serverul nu răspunde,
 * metodele întorc null, iar planificarea folosește estimări.
 */
final class OsrmRoads implements RoadNetwork
{
    private readonly string $baseUrl;

    public function __construct(
        string $baseUrl,
        private readonly HttpClient $http,
        private readonly RoadCache $cache,
        private readonly Clock $clock,
    ) {
        $this->baseUrl = rtrim($baseUrl, '/');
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
        $keys   = array_values(array_unique(array_map(Geometry::key(...), $points)));
        $result = ['km' => [], 'min' => []];
        if (count($keys) < 2) {
            return $result;
        }

        $rows = $this->cache->distances($keys);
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

        $this->cache->saveDistances($keys, $batch);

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

        $cached = $this->cache->route($hash);
        if ($cached) {
            return $cached;
        }

        $data = $this->get("/route/v1/driving/{$coords}?overview=full&geometries=geojson");
        if (($data['code'] ?? null) !== 'Ok') {
            return null;
        }

        $route = $data['routes'][0];
        $value = [
            'coords'  => Geometry::simplify(array_map(static fn ($c) => [round($c[1], 5), round($c[0], 5)], $route['geometry']['coordinates'])),
            'km'      => round($route['distance'] / 1000, 1),
            'minutes' => round($route['duration'] / 60),
        ];
        $this->cache->saveRoute($hash, $value, $this->clock->now()->format('Y-m-d H:i:s'));

        return $value;
    }

    /** @return array<string, mixed>|null */
    private function get(string $path): ?array
    {
        return $this->http->getJson($this->baseUrl . $path);
    }
}
