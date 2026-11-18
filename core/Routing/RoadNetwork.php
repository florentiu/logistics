<?php

namespace Tms\Routing;

/** Distanțe și drumuri reale. Dacă nu sunt disponibile, metodele întorc null. */
interface RoadNetwork
{
    /**
     * Distanțele (km) și duratele (minute) între toate punctele, după Geometry::key.
     *
     * @param list<array{lat: float, lng: float}> $points
     *
     * @return array{km: array<string, array<string, float>>, min: array<string, array<string, float>>}|null
     */
    public function matrix(array $points): ?array;

    /**
     * Drumul printre puncte, în ordine.
     *
     * @param list<array{lat: float, lng: float}> $points
     *
     * @return array{coords: list<array{0: float, 1: float}>, km: float, minutes: float}|null
     */
    public function route(array $points): ?array;
}
