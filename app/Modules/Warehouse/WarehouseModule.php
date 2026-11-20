<?php

namespace App\Modules\Warehouse;

use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Warehouse\Attention\StockAttention;
use App\Modules\Warehouse\Http\PickingApiController;
use App\Modules\Warehouse\Http\WarehouseApiController;
use App\Modules\Warehouse\Http\WarehouseController;
use App\Modules\Warehouse\Infrastructure\DbPickRepository;
use App\Modules\Warehouse\Infrastructure\DbWarehouseRepository;
use App\Modules\Warehouse\Infrastructure\StockOnReceipt;
use App\Modules\Warehouse\Infrastructure\StockSearchSource;
use App\Modules\Warehouse\Synthetic\SyntheticWarehouse;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\WarehouseRepository;

/**
 * Depozit: stocul pe locații. Marfa recepționată la Sosiri intră în zona de recepție
 * (se înscrie la Sosiri ca observator al recepției), se depozitează pe rafturi, se culege
 * pentru comenzi în zona de expediere și iese la încărcare; fiecare mișcare rămâne în
 * registru. Nucleul: Tms\Warehouse.
 */
final class WarehouseModule extends Module
{
    public function id(): string
    {
        return 'warehouse';
    }

    public function title(): string
    {
        return 'Depozit';
    }

    public function requires(): array
    {
        return ['inbound', 'orders']; // marfa intră din recepțiile Sosirilor și se culege pentru comenzi
    }

    public function register(Application $app): void
    {
        $app->bind(WarehouseRepository::class, DbWarehouseRepository::class);
        $app->bind(PickRepository::class, DbPickRepository::class);
        $app->tag([StockOnReceipt::class], 'inbound.observers'); // la recepție: marfa bună intră în stoc
    }

    public function routes(): void
    {
        Route::get('warehouse', [WarehouseController::class, 'index']);
        Route::get('warehouse/putaway', [WarehouseController::class, 'putaway']);
        Route::get('warehouse/picking', [WarehouseController::class, 'picking']);
        Route::get('warehouse/locations', [WarehouseController::class, 'locations']);
        Route::get('warehouse/moves', [WarehouseController::class, 'moves']);

        Route::prefix('api')->group(static function () {
            Route::post('stock/putaway', [WarehouseApiController::class, 'putaway']);
            Route::post('locations/{code}/block', [WarehouseApiController::class, 'block']);
            Route::post('locations/{code}/unblock', [WarehouseApiController::class, 'unblock']);
            Route::post('picks/prepare', [PickingApiController::class, 'prepare']);
            Route::post('picks/refill', [PickingApiController::class, 'refillAll']);
            Route::post('picks/{id}/refill', [PickingApiController::class, 'refill'])->whereNumber('id');
            Route::post('picks/{id}/pick', [PickingApiController::class, 'pick'])->whereNumber('id');
            Route::post('picks/{id}/load', [PickingApiController::class, 'load'])->whereNumber('id');
        });
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Warehouse, 'warehouse', 'Stoc', '<path d="M3 21V8l9-5 9 5v13"/><path d="M7 21v-9h10v9M7 15h10M7 18h10"/>', 10, key: 'k'),
            new MenuItem(Area::Warehouse, 'warehouse/putaway', 'Depozitare', '<path d="M4 20h16M6 20V10h12v10"/><path d="M12 3v9M8.5 8.5 12 12l3.5-3.5"/>', 20, key: 'd'),
            new MenuItem(Area::Warehouse, 'warehouse/picking', 'Culegere', '<path d="M4 7h16v13H4zM4 7l2-4h12l2 4"/><path d="M9 12l2 2 4-4"/>', 25, key: 'g'),
            new MenuItem(Area::Warehouse, 'warehouse/locations', 'Locații', '<rect x="3" y="3" width="18" height="18"/><path d="M3 9h18M3 15h18M9 3v18M15 3v18"/>', 30, key: 'l'),
            new MenuItem(Area::Warehouse, 'warehouse/moves', 'Mișcări', '<path d="M4 7h13l-3-3M20 17H7l3 3"/>', 40, key: 'u'),
        ];
    }

    public function search(): array
    {
        return [StockSearchSource::class];
    }

    public function attention(): array
    {
        return [StockAttention::class];
    }

    public function synthetic(): array
    {
        return [SyntheticWarehouse::class];
    }
}
