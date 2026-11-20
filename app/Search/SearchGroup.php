<?php

namespace App\Search;

use JsonSerializable;

/** Rezultatele unei surse de căutare („Comenzi” și ce s-a găsit în ele). */
final readonly class SearchGroup implements JsonSerializable
{
    /** @param list<SearchHit> $hits */
    public function __construct(public string $title, public array $hits)
    {
    }

    /** Are un rezultat al cărui titlu începe cu textul căutat (un cod scris întreg sau de la început)? */
    public function startsWith(string $query): bool
    {
        $needle = Search::normalize($query);

        return array_any($this->hits, static fn (SearchHit $hit) => str_starts_with(Search::normalize($hit->title), $needle));
    }

    /** @return array{title: string, hits: list<SearchHit>} */
    public function jsonSerialize(): array
    {
        return ['title' => $this->title, 'hits' => $this->hits];
    }
}
