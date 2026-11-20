<?php

namespace App\Modules\Inbound\Infrastructure;

use App\Search\SearchHit;
use App\Search\SearchSource;
use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Illuminate\Database\Query\Builder;
use Tms\Inbound\ArrivalStatus;

/**
 * Sosirile, în căutarea aplicației: după numărul avizului, furnizor sau numărul auto
 * (cu sau fără spații). Avizul scris întreg vine primul, apoi cele mai noi. Rezultatul
 * deschide lista Sosiri în ziua sosirii, filtrată pe aviz.
 */
final class ArrivalSearchSource implements SearchSource
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function title(): string
    {
        return 'Sosiri';
    }

    public function find(string $query, int $limit): array
    {
        $plate = str_replace([' ', '-'], '', $query);
        $rows  = $this->db->table('arrivals')
            ->where(static fn (Builder $q) => $q->whereLike('number', "%{$query}%")
                ->orWhereLike('supplier', "%{$query}%")
                ->orWhereRaw("REPLACE(REPLACE(COALESCE(plate, ''), ' ', ''), '-', '') ILIKE ?", ["%{$plate}%"]))
            ->orderByRaw('CASE WHEN LOWER(number) = LOWER(?) THEN 0 ELSE 1 END', [$query])
            ->orderByDesc('expected_at')
            ->limit($limit)
            ->get(['number', 'supplier', 'plate', 'expected_at', 'status']);

        return array_values($rows->map(static function (object $row): SearchHit {
            $at = new DateTimeImmutable((string) $row->expected_at);

            return new SearchHit(
                title: (string) $row->number,
                url: 'inbound?' . http_build_query(['date' => $at->format('Y-m-d'), 'q' => $row->number]),
                detail: implode(' · ', array_filter([(string) $row->supplier, (string) ($row->plate ?? '')])),
                hint: $at->format('d.m, H:i') . ' · ' . (ArrivalStatus::tryFrom((string) $row->status)?->title() ?? ''),
            );
        })->all());
    }
}
