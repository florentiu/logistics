<?php

namespace Tms\Orders;

/**
 * Comenzile primite.
 *
 * Un rând are forma tabelei de comenzi: number, received_at, client, client_cui,
 * street, street_no, postal_code, city, county, zone, lat, lng,
 * packages (JSON sau listă: l, w, h în cm, kg), lines (JSON sau listă, pentru e-Transport).
 */
interface OrderRepository
{
    /**
     * Comenzile primite în [$from, $to), în ordinea primirii ($to null = până acum).
     *
     * @return list<array<string, mixed>>
     */
    public function between(string $from, ?string $to): array;

    /** Comanda cu numărul dat, sau null. */
    public function find(string $number): ?array;

    /** Numărul pentru următoarea comandă (vezi OrderNumber). */
    public function nextNumber(): string;

    /** Salvează o comandă nouă (cu număr). */
    public function add(array $row): void;
}
