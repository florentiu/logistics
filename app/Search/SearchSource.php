<?php

namespace App\Search;

/**
 * Ceva în care caută căutarea aplicației (Ctrl K): comenzile, expedierile, vehiculele.
 * Le dau modulele (Module::search()); fiecare sursă e un grup de rezultate.
 */
interface SearchSource
{
    /** Numele grupului de rezultate („Comenzi”). */
    public function title(): string;

    /**
     * Ce se potrivește cu textul căutat, cel mai potrivit întâi.
     *
     * @param string $query textul căutat, curățat (cel puțin Search::MIN_LENGTH caractere)
     *
     * @return list<SearchHit> cel mult $limit
     */
    public function find(string $query, int $limit): array;
}
