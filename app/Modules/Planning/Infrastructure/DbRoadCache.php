<?php

namespace App\Modules\Planning\Infrastructure;

use App\Infrastructure\Rows;
use Illuminate\Database\ConnectionInterface;
use Tms\Routing\RoadCache;

/** Distanțele (road_distances) și drumurile (road_routes) aflate de la serverul de rutare. */
final class DbRoadCache implements RoadCache
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function distances(array $keys): array
    {
        return Rows::all($this->db->table('road_distances')->whereIn('from_key', $keys)->whereIn('to_key', $keys)->get());
    }

    public function saveDistances(array $keys, array $rows): void
    {
        $this->db->transaction(function () use ($keys, $rows) {
            $this->db->table('road_distances')->whereIn('from_key', $keys)->whereIn('to_key', $keys)->delete();
            foreach (array_chunk($rows, 300) as $chunk) {
                $this->db->table('road_distances')->insert($chunk);
            }
        });
    }

    public function route(string $hash): ?array
    {
        $cached = $this->db->table('road_routes')->where('route_key', $hash)->first();

        return $cached
            ? ['coords' => json_decode($cached->geometry, true), 'km' => (float) $cached->km, 'minutes' => (float) $cached->minutes]
            : null;
    }

    public function saveRoute(string $hash, array $route, string $createdAt): void
    {
        $this->db->table('road_routes')->updateOrInsert(['route_key' => $hash], [
            'km'         => $route['km'],
            'minutes'    => $route['minutes'],
            'geometry'   => json_encode($route['coords']),
            'created_at' => $createdAt,
        ]);
    }
}
