<?php

namespace Tms\Routing;

/** Distanțele și drumurile deja aflate de la serverul de rutare. */
interface RoadCache
{
    /**
     * Distanțele păstrate între punctele date (cheile Geometry::key).
     *
     * @param list<string> $keys
     *
     * @return list<array{from_key: string, to_key: string, km: float, minutes: float}>
     */
    public function distances(array $keys): array;

    /**
     * Înlocuiește distanțele dintre punctele date, într-o singură tranzacție.
     *
     * @param list<string>                                                              $keys
     * @param list<array{from_key: string, to_key: string, km: float, minutes: float}> $rows
     */
    public function saveDistances(array $keys, array $rows): void;

    /** @return array{coords: list<array{0: float, 1: float}>, km: float, minutes: float}|null */
    public function route(string $hash): ?array;

    /** @param array{coords: list<array{0: float, 1: float}>, km: float, minutes: float} $route */
    public function saveRoute(string $hash, array $route, string $createdAt): void;
}
