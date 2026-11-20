<?php

namespace Tms\Warehouse;

use DateTimeImmutable;

/** Locațiile depozitului, stocul pe locații și registrul mișcărilor. */
interface WarehouseRepository
{
    /** @return list<Location> toate, rafturile în ordinea codului, apoi zonele (recepție, expediere) */
    public function locations(): array;

    public function location(string $code): ?Location;

    public function saveLocation(Location $location): void;

    /** @return list<StockItem> tot stocul, pe produs, apoi pe locație */
    public function stock(): array;

    /** @return list<StockItem> stocul dintr-o locație */
    public function stockAt(string $location): array;

    /** @return list<StockItem> unde e un produs */
    public function stockOf(string $productCode): array;

    /** Pune mișcarea în registru și schimbă stocul locațiilor (din $from scade, în $to crește; null = în afara depozitului), deodată. */
    public function record(StockMove $move): void;

    /**
     * Intrările din recepții între $from (exclusiv) și $to (inclusiv), în ordinea orei.
     *
     * @return list<StockMove>
     */
    public function receiptsBetween(DateTimeImmutable $from, DateTimeImmutable $to): array;

    /** A intrat deja în stoc produsul acesta de la avizul acesta? */
    public function hasReceipt(string $reference, string $productCode): bool;

    /**
     * Mișcările dintr-o zi, cele mai noi întâi.
     *
     * @return list<StockMove>
     */
    public function movesOn(DateTimeImmutable $day): array;
}
