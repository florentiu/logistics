<?php

namespace App\Modules\Fleet\Infrastructure;

use App\Search\Search;
use App\Search\SearchHit;
use App\Search\SearchSource;
use Tms\Fleet\FleetRepository;
use Tms\Fleet\Vehicle;

/**
 * Mașinile flotei, în căutarea aplicației: după numărul de înmatriculare (cu sau fără
 * spații), șofer sau tip. Rezultatul deschide pagina Vehicule pe mașina respectivă.
 */
final class VehicleSearchSource implements SearchSource
{
    public function __construct(private readonly FleetRepository $fleet)
    {
    }

    public function title(): string
    {
        return 'Vehicule';
    }

    public function find(string $query, int $limit): array
    {
        $needle  = Search::normalize($query);
        $matches = array_filter($this->fleet->all(), static fn (Vehicle $v) => array_any(
            [$v->plate, $v->driver ?? '', $v->type],
            static fn (string $field) => str_contains(Search::normalize($field), $needle),
        ));
        // numărul de înmatriculare care începe cu textul căutat, înaintea celorlalte
        usort($matches, static fn (Vehicle $a, Vehicle $b) => str_starts_with(Search::normalize($b->plate), $needle) <=> str_starts_with(Search::normalize($a->plate), $needle));

        return array_map(static fn (Vehicle $v) => new SearchHit(
            title: $v->plate,
            url: 'vehicles?' . http_build_query(['v' => $v->id]),
            detail: implode(' · ', array_filter([$v->type, $v->driver ?? ''])),
            hint: number_format($v->capacityM3(), 1, ',', '.') . ' m³',
        ), array_slice($matches, 0, $limit));
    }
}
