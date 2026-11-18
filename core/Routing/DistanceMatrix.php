<?php

namespace Tms\Routing;

use Tms\Geo\Point;

/**
 * Distanțele pe drum între puncte: reale (din RoadNetwork::matrix), iar unde
 * lipsesc, estimate: linie dreaptă × 1,2, cu 65 km/h.
 */
final readonly class DistanceMatrix
{
    private const ROAD_FACTOR   = 1.2; // drumul e cam cu 20% mai lung decât linia dreaptă
    private const ESTIMATED_KMH = 65;  // viteza medie estimată

    /** @param array{km: array<string, array<string, float>>, min: array<string, array<string, float>>}|null $matrix */
    public function __construct(private ?array $matrix = null)
    {
    }

    /** Avem distanțe de la serverul de rutare (nu doar estimări). */
    public function isReal(): bool
    {
        return $this->matrix !== null;
    }

    public function km(Point $from, Point $to): float
    {
        [$a, $b] = [$from->key(), $to->key()];
        if ($a === $b) {
            return 0.0;
        }

        return $this->matrix['km'][$a][$b] ?? self::estimateKm($from, $to);
    }

    public function minutes(Point $from, Point $to): float
    {
        [$a, $b] = [$from->key(), $to->key()];
        if ($a === $b) {
            return 0.0;
        }

        return $this->matrix['min'][$a][$b] ?? self::estimateKm($from, $to) / self::ESTIMATED_KMH * 60;
    }

    /**
     * Drumul depozit → opriri, în ordine → depozit (0 fără opriri).
     *
     * @param list<Point> $stops
     */
    public function roundTripKm(Point $depot, array $stops): float
    {
        return $this->roundTrip($depot, $stops, $this->km(...));
    }

    /** @param list<Point> $stops */
    public function roundTripMinutes(Point $depot, array $stops): float
    {
        return $this->roundTrip($depot, $stops, $this->minutes(...));
    }

    /** Linie dreaptă (haversine) × 1,2. */
    public static function estimateKm(Point $from, Point $to): float
    {
        $rad  = M_PI / 180;
        $dLat = ($to->lat - $from->lat) * $rad;
        $dLng = ($to->lng - $from->lng) * $rad;
        $h    = sin($dLat / 2) ** 2 + cos($from->lat * $rad) * cos($to->lat * $rad) * sin($dLng / 2) ** 2;

        return 2 * 6371 * asin(sqrt($h)) * self::ROAD_FACTOR;
    }

    /**
     * @param callable(Point, Point): float $leg
     * @param list<Point> $stops
     */
    private function roundTrip(Point $depot, array $stops, callable $leg): float
    {
        if (! $stops) {
            return 0.0;
        }
        $total = 0.0;
        $here  = $depot;
        foreach ($stops as $stop) {
            $total += $leg($here, $stop);
            $here = $stop;
        }

        return $total + $leg($here, $depot);
    }
}
