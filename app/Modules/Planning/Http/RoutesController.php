<?php

namespace App\Modules\Planning\Http;

use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Routing\RoadNetwork;

/** GET /api/routes?p=lng,lat;lng,lat;...: drumul real printre puncte (serverul de rutare), pentru hartă. */
class RoutesController extends Controller
{
    private const MAX_POINTS = 100;

    public function index(Request $request, RoadNetwork $roads): JsonResponse
    {
        $raw  = (string) $request->query('p');
        $pair = '-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?';
        if (! preg_match("/^{$pair}(?:;{$pair})+$/", $raw) || substr_count($raw, ';') >= self::MAX_POINTS) {
            return $this->json(['error' => 'Parametrul p: lng,lat;lng,lat;… (2–100 puncte).'], 400);
        }

        $points = array_map(static function (string $pair): array {
            [$lng, $lat] = array_map('floatval', explode(',', $pair));

            return ['lat' => $lat, 'lng' => $lng];
        }, explode(';', $raw));

        $route = $roads->route($points);

        return $route ? $this->json($route) : $this->json(['error' => 'Serverul de rutare nu răspunde.'], 503);
    }
}
