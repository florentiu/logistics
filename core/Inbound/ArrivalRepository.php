<?php

namespace Tms\Inbound;

/** Sosirile (avizele) și liniile lor. */
interface ArrivalRepository
{
    public function find(int $id): ?Arrival;

    public function findByNumber(string $number): ?Arrival;

    /**
     * Sosirile așteptate în ziua dată (Y-m-d), în ordinea orei.
     *
     * @return list<Arrival>
     */
    public function ofDay(string $date): array;

    /** Cine se descarcă acum la rampa dată (null = liberă). */
    public function unloadingAt(int $dock): ?Arrival;

    /**
     * Sosirile recepționate cu diferențe încă nelămurite, cele mai vechi întâi.
     *
     * @return list<Arrival>
     */
    public function withOpenIssues(): array;

    /** Salvează și o întoarce cu id (una nouă îl primește acum). */
    public function save(Arrival $arrival): Arrival;
}
