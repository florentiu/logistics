<?php

namespace App\Modules\Shipping\Infrastructure;

use App\Search\SearchHit;
use App\Search\SearchSource;
use Tms\Shipping\ShipmentStatus;

/**
 * Expedierile, în căutarea aplicației: după AWB, comandă sau client, cele mai recente
 * întâi. Rezultatul deschide pagina Expedieri filtrată pe AWB (sau pe comandă, cât
 * timp expedierea nu are AWB).
 */
final class ShipmentSearchSource implements SearchSource
{
    public function __construct(private readonly ShipmentSearch $shipments)
    {
    }

    public function title(): string
    {
        return 'Expedieri';
    }

    public function find(string $query, int $limit): array
    {
        $rows = $this->shipments->query(null, $query, null)->limit($limit)->get();

        return array_values($rows->map(static function (object $row): SearchHit {
            $awb  = (string) ($row->awb ?? '');
            $code = $awb !== '' ? $awb : (string) $row->order_number;

            return new SearchHit(
                title: $code,
                url: 'shipments?' . http_build_query(['q' => $code]),
                detail: implode(' · ', array_filter([$awb !== '' ? (string) $row->order_number : '', (string) ($row->client ?? ''), (string) ($row->city ?? '')])),
                hint: ShipmentStatus::tryFrom((string) $row->status)?->title() ?? '',
            );
        })->all());
    }
}
