<?php

namespace App\Modules\Warehouse\Http;

use App\Http\Controllers\Controller;
use App\Search\Search;
use DateTimeImmutable;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Shared\Clock;
use Tms\Warehouse\Location;
use Tms\Warehouse\Pick;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\WarehouseRepository;
use Tms\Warehouse\WarehouseService;

/** Paginile Depozit: stocul pe produse, depozitarea, culegerea, locațiile și mișcările. Randate pe server. */
class WarehouseController extends Controller
{
    /** Stocul pe produse (?q= cod, denumire sau locație): cât e în total, cât așteaptă în recepție, cât e cules (la expediere) și pe ce rafturi. */
    public function index(Request $request, WarehouseRepository $warehouse): View
    {
        $text     = trim((string) $request->query('q'));
        $needle   = Search::normalize($text);
        $products = [];
        foreach ($warehouse->stock() as $item) {
            $product = $products[$item->productCode] ??= ['code' => $item->productCode, 'name' => $item->productName, 'unit' => $item->unit, 'total' => 0.0, 'receiving' => 0.0, 'dispatch' => 0.0, 'racks' => []];
            $product['total'] += $item->quantity;
            if ($item->location === Location::RECEIVING) {
                $product['receiving'] += $item->quantity;
            } elseif ($item->location === Location::DISPATCH) {
                $product['dispatch'] += $item->quantity;
            } else {
                $product['racks'][$item->location] = $item->quantity;
            }
            $products[$item->productCode] = $product;
        }
        $shown = array_values(array_filter($products, static fn (array $p) => $needle === ''
            || str_contains(Search::normalize($p['code'] . ' ' . $p['name'] . ' ' . implode(' ', array_keys($p['racks']))), $needle)));

        return view('warehouse::index', ['title' => 'Stoc', 'products' => $shown, 'total' => count($products), 'q' => $text]);
    }

    /** Ce așteaptă în zona de recepție, cu raftul sugerat pentru fiecare produs. */
    public function putaway(WarehouseService $service, WarehouseRepository $warehouse): View
    {
        $waiting = $service->waiting();

        return view('warehouse::putaway', [
            'title'       => 'Depozitare',
            'items'       => $waiting,
            'suggestions' => array_combine(
                array_map(static fn (StockItem $i) => $i->productCode, $waiting),
                array_map(static fn (StockItem $i) => $service->suggest($i->productCode)?->code, $waiting),
            ),
            'racks' => array_values(array_filter($warehouse->locations(), static fn (Location $l) => $l->isRack() && ! $l->isBlocked())),
        ]);
    }

    /** Culegerea: comenzile fără listă, listele de cules și ce e cules și așteaptă încărcarea. */
    public function picking(PickingService $picking, PickRepository $picks): View
    {
        return view('warehouse::picking', [
            'title'   => 'Culegere',
            'pending' => $picking->pending(),
            'open'    => $picks->withStatus(PickStatus::Open),
            'picked'  => $picks->withStatus(PickStatus::Picked),
            'refill'  => array_map(static fn (Pick $p) => (int) $p->id, $picking->refillable()),
        ]);
    }

    /** Rafturile, pe rânduri, cu ce e în fiecare și care sunt blocate (?q= cod sau produs). */
    public function locations(Request $request, WarehouseRepository $warehouse): View
    {
        $byLocation = [];
        foreach ($warehouse->stock() as $item) {
            $byLocation[$item->location][] = $item;
        }
        $rows = [];
        foreach ($warehouse->locations() as $location) {
            if ($location->isRack()) {
                $rows[$location->row][$location->column][$location->level] = $location;
            }
        }

        return view('warehouse::locations', [
            'title'   => 'Locații',
            'rows'    => $rows,
            'stock'   => $byLocation,
            'blocked' => count(array_filter($warehouse->locations(), static fn (Location $l) => $l->isBlocked())),
            'q'       => trim((string) $request->query('q')),
        ]);
    }

    /** Registrul de stoc al unei zile (?date=Y-m-d). */
    public function moves(Request $request, WarehouseRepository $warehouse, Clock $clock): View
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $request->query('date')) ?: $clock->now()->setTime(0, 0);

        return view('warehouse::moves', ['title' => 'Mișcări', 'moves' => $warehouse->movesOn($day), 'date' => $day->format('Y-m-d')]);
    }
}
