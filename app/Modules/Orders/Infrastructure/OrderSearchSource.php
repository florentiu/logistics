<?php

namespace App\Modules\Orders\Infrastructure;

use App\Search\SearchHit;
use App\Search\SearchSource;
use DateTimeImmutable;

/**
 * Comenzile, în căutarea aplicației: după număr, client sau localitate, din orice zi.
 * Numărul scris întreg vine primul, apoi cele mai noi. Rezultatul deschide pagina
 * Comenzi în ziua comenzii, filtrată pe ea.
 */
final class OrderSearchSource implements SearchSource
{
    public function __construct(private readonly OrderSearch $orders)
    {
    }

    public function title(): string
    {
        return 'Comenzi';
    }

    public function find(string $query, int $limit): array
    {
        $rows = $this->orders->query(null, $query, null)
            ->orderByRaw('CASE WHEN LOWER(number) = LOWER(?) THEN 0 ELSE 1 END', [$query])
            ->orderByDesc('received_at')->orderByDesc('id')
            ->limit($limit)
            ->get(['number', 'received_at', 'client', 'city', 'county']);

        return array_values($rows->map(static function (object $row): SearchHit {
            $received = new DateTimeImmutable((string) $row->received_at);

            return new SearchHit(
                title: (string) $row->number,
                url: 'orders?' . http_build_query(['date' => $received->format('Y-m-d'), 'q' => $row->number]),
                detail: "{$row->client} · {$row->city}, {$row->county}",
                hint: $received->format('d.m.Y, H:i'),
            );
        })->all());
    }
}
