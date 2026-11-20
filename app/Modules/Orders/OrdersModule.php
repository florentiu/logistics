<?php

namespace App\Modules\Orders;

use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Orders\Http\OrdersApiController;
use App\Modules\Orders\Http\OrdersController;
use App\Modules\Orders\Infrastructure\DbOrderRepository;
use App\Modules\Orders\Infrastructure\OrderSearchSource;
use App\Modules\Orders\Synthetic\SyntheticOrders;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Orders\OrderRepository;

/** Comenzi: comenzile primite (tabelul cu filtre), API-ul lor și căutarea după număr. Nucleul: Tms\Orders. */
final class OrdersModule extends Module
{
    public function id(): string
    {
        return 'orders';
    }

    public function title(): string
    {
        return 'Comenzi';
    }

    public function register(Application $app): void
    {
        $app->bind(OrderRepository::class, DbOrderRepository::class);
    }

    public function routes(): void
    {
        Route::get('orders', [OrdersController::class, 'index']);
        Route::get('api/orders', [OrdersApiController::class, 'index']);
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'orders', 'Comenzi', '<rect x="5" y="4" width="14" height="17"/><rect x="9" y="2" width="6" height="4"/><path d="M9 11h6M9 15h4"/>', 10, key: 'c'),
        ];
    }

    public function search(): array
    {
        return [OrderSearchSource::class];
    }

    public function synthetic(): array
    {
        return [SyntheticOrders::class];
    }
}
