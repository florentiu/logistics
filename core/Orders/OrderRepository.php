<?php

namespace Tms\Orders;

/**
 * Comenzile primite.
 *
 * Implementările citesc rânduri în forma tabelei de comenzi și le dau prin
 * Order::fromRow: number, received_at, client, client_cui, street, street_no,
 * postal_code, city, county, zone, lat, lng, packages (JSON sau listă: l, w, h în cm,
 * kg), lines (JSON sau listă, pentru e-Transport).
 */
interface OrderRepository
{
    /**
     * Comenzile primite în [$from, $to), în ordinea primirii ($to null = până acum).
     *
     * @return list<Order>
     */
    public function between(string $from, ?string $to): array;

    /** Comanda cu numărul dat, sau null. */
    public function find(string $number): ?Order;

    /**
     * Comenzile cu numerele date, după număr; cele care nu există lipsesc.
     *
     * @param list<string> $numbers
     *
     * @return array<string, Order>
     */
    public function findMany(array $numbers): array;
}
