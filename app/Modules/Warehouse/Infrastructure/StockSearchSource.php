<?php

namespace App\Modules\Warehouse\Infrastructure;

use App\Search\Search;
use App\Search\SearchHit;
use App\Search\SearchSource;
use Tms\Shared\Quantity;
use Tms\Warehouse\Location;
use Tms\Warehouse\WarehouseRepository;

/**
 * Stocul, în căutarea aplicației: produsele după cod sau denumire (cu totalul și
 * locațiile lor) și locațiile după cod. Codul scris de la început vine primul.
 */
final class StockSearchSource implements SearchSource
{
    public function __construct(private readonly WarehouseRepository $warehouse)
    {
    }

    public function title(): string
    {
        return 'Stoc';
    }

    public function find(string $query, int $limit): array
    {
        $needle   = Search::normalize($query);
        $products = [];
        foreach ($this->warehouse->stock() as $item) {
            if (! str_contains(Search::normalize("{$item->productCode} {$item->productName}"), $needle)) {
                continue;
            }
            $product = $products[$item->productCode] ?? ['name' => $item->productName, 'unit' => $item->unit, 'total' => 0.0, 'places' => []];
            $product['total'] += $item->quantity;
            $product['places'][] = $item->location === Location::RECEIVING || $item->location === Location::DISPATCH ? mb_strtolower(Location::titleOf($item->location)) : $item->location;
            $products[$item->productCode] = $product;
        }

        $hits = [];
        foreach ($products as $code => $product) {
            $hits[] = new SearchHit(
                title: (string) $code,
                url: 'warehouse?' . http_build_query(['q' => $code]),
                detail: $product['name'] . ' · ' . implode(', ', array_slice($product['places'], 0, 4)) . (count($product['places']) > 4 ? ' …' : ''),
                hint: Quantity::format($product['total']) . ' ' . $product['unit'],
            );
        }
        foreach ($this->warehouse->locations() as $location) {
            if ($location->isRack() && str_starts_with(Search::normalize($location->code), $needle)) {
                $hits[] = new SearchHit($location->code, 'warehouse/locations?' . http_build_query(['q' => $location->code]), 'Locație', $location->isBlocked() ? 'blocată' : '');
            }
        }
        usort($hits, static fn (SearchHit $a, SearchHit $b) => str_starts_with(Search::normalize($b->title), $needle) <=> str_starts_with(Search::normalize($a->title), $needle));

        return array_slice($hits, 0, $limit);
    }
}
