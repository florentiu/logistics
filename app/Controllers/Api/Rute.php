<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use App\Libraries\Routing;
use CodeIgniter\HTTP\ResponseInterface;

/**
 * GET /api/rute?p=lng,lat;lng,lat;...
 * Drumul real printre puncte (de la serverul nostru de rutare), pentru hartă.
 */
class Rute extends BaseController
{
    private const MAX_POINTS = 100;

    public function index(): ResponseInterface
    {
        $raw = (string) $this->request->getGet('p');
        $pair = '-?\d{1,3}(?:\.\d+)?,-?\d{1,3}(?:\.\d+)?';

        if (! preg_match("/^{$pair}(?:;{$pair})+$/", $raw) || substr_count($raw, ';') >= self::MAX_POINTS) {
            return $this->response->setStatusCode(400)->setJSON(['error' => 'Parametrul p: lng,lat;lng,lat;… (2–100 puncte).']);
        }

        $points = array_map(static function (string $pair): array {
            [$lng, $lat] = array_map('floatval', explode(',', $pair));

            return ['lat' => $lat, 'lng' => $lng];
        }, explode(';', $raw));

        $route = (new Routing())->route($points);

        return $route
            ? $this->response->setJSON($route)
            : $this->response->setStatusCode(503)->setJSON(['error' => 'Serverul de rutare nu răspunde.']);
    }
}
