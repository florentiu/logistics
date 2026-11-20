<?php

namespace App\Modules\Inbound;

use App\Modules\Area;
use App\Modules\Inbound\Attention\ArrivalAttention;
use App\Modules\Inbound\Http\ArrivalsApiController;
use App\Modules\Inbound\Http\InboundController;
use App\Modules\Inbound\Infrastructure\ArrivalSearchSource;
use App\Modules\Inbound\Infrastructure\DbArrivalRepository;
use App\Modules\Inbound\Synthetic\SyntheticInbound;
use App\Modules\MenuItem;
use App\Modules\Module;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\InboundRules;
use Tms\Inbound\InboundService;

/**
 * Sosiri: marfa care vine de la furnizori. Avizele (din ERP), camioanele la poartă,
 * rampele pe ore, recepția pe produse și diferențele de lămurit. Nucleul: Tms\Inbound.
 */
final class InboundModule extends Module
{
    public function id(): string
    {
        return 'inbound';
    }

    public function title(): string
    {
        return 'Sosiri';
    }

    public function register(Application $app): void
    {
        $app->bind(ArrivalRepository::class, DbArrivalRepository::class);
        $app->bind(InboundRules::class, static fn () => InboundRules::defaults());
        // cine află când se recepționează o sosire: observatorii înscriși de module (eticheta inbound.observers)
        $app->when(InboundService::class)->needs('$observers')->giveTagged('inbound.observers');
    }

    public function routes(): void
    {
        Route::get('inbound', [InboundController::class, 'index']);
        Route::get('inbound/docks', [InboundController::class, 'docks']);
        Route::get('inbound/issues', [InboundController::class, 'issues']);
        Route::get('inbound/receive/{id}', [InboundController::class, 'receive'])->whereNumber('id');

        Route::prefix('api/arrivals/{id}')->whereNumber('id')->group(static function () {
            Route::post('check-in', [ArrivalsApiController::class, 'checkIn']);
            Route::post('dock', [ArrivalsApiController::class, 'dock']);
            Route::post('receive', [ArrivalsApiController::class, 'receive']);
            Route::post('depart', [ArrivalsApiController::class, 'depart']);
            Route::post('cancel', [ArrivalsApiController::class, 'cancel']);
            Route::post('resolve', [ArrivalsApiController::class, 'resolve']);
        });
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Inbound, 'inbound', 'Sosiri', '<path d="M2 7h12v10H2zM14 10h4l4 3v4h-8"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="18" r="2"/><path d="M8 3v5M5.5 5.5 8 8l2.5-2.5"/>', 10, key: 'o'),
            new MenuItem(Area::Inbound, 'inbound/docks', 'Rampe', '<path d="M3 21V9l9-6 9 6v12"/><path d="M7 21v-8h10v8M7 17h10"/>', 20, key: 'm'),
            new MenuItem(Area::Inbound, 'inbound/issues', 'Neconformități', '<path d="M5 3h10l4 4v14H5z"/><path d="M12 9v5M12 17v.5"/>', 30, key: 'n'),
        ];
    }

    public function search(): array
    {
        return [ArrivalSearchSource::class];
    }

    public function attention(): array
    {
        return [ArrivalAttention::class];
    }

    public function synthetic(): array
    {
        return [SyntheticInbound::class];
    }
}
