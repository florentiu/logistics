<?php

namespace App\Modules\Loading;

use App\Modules\Area;
use App\Modules\Loading\Http\LoadingApiController;
use App\Modules\Loading\Http\LoadingController;
use App\Modules\Loading\Infrastructure\DbLoadRepository;
use App\Modules\Loading\Synthetic\SyntheticLoading;
use App\Modules\MenuItem;
use App\Modules\Module;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Loading\LoadRepository;

/**
 * Încărcare: legătura dintre Depozit și Transport. Pentru planul confirmat, fiecare
 * mașină din flotă și fiecare transportator e o încărcătură, cu comenzile ei în ordinea
 * încărcării și cu ce e cules; se încarcă dintr-un clic, când tot e cules. Fără modulul
 * acesta, Depozitul încarcă pe comandă (pagina Culegere). Nucleul: Tms\Loading.
 */
final class LoadingModule extends Module
{
    public function id(): string
    {
        return 'loading';
    }

    public function title(): string
    {
        return 'Încărcare';
    }

    public function requires(): array
    {
        return ['warehouse', 'planning']; // ce e cules și planul confirmat
    }

    public function register(Application $app): void
    {
        $app->bind(LoadRepository::class, DbLoadRepository::class);
    }

    public function routes(): void
    {
        Route::get('warehouse/loading', [LoadingController::class, 'index']);
        Route::post('api/loads/load', [LoadingApiController::class, 'load']);
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Warehouse, 'warehouse/loading', 'Încărcare', '<path d="M9 6h9v11H9zM18 10h3v7h-3"/><circle cx="12" cy="19" r="1.5"/><circle cx="19.5" cy="19" r="1.5"/><path d="M2 11.5h5M5 9l2 2.5L5 14"/>', 27, key: 'b'),
        ];
    }

    public function synthetic(): array
    {
        return [SyntheticLoading::class];
    }
}
