<?php

namespace Tms\Routing;

use Tms\Geo\Point;

/** Calcule pe puncte și drumuri, fără server de rutare. */
final class Geometry
{
    /**
     * Cheia unui punct dat ca array (vezi Point::key).
     *
     * @param array{lat: float|string, lng: float|string} $point
     */
    public static function key(array $point): string
    {
        return Point::of($point)->key();
    }

    /**
     * Mai puține puncte pe drum, aceeași formă (Douglas-Peucker, toleranță ~10 m).
     *
     * @param list<array{0: float, 1: float}> $points [lat, lng]
     * @return list<array{0: float, 1: float}>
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
}
