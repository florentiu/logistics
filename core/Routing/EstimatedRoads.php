<?php

namespace Tms\Routing;

/** Fără server de rutare: planificarea folosește estimări (linie dreaptă × 1,2). */
final class EstimatedRoads implements RoadNetwork
{
    public function matrix(array $points): ?array
    {
        return null;
    }

    public function route(array $points): ?array
    {
        return null;
    }
}
