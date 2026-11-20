<?php

namespace App\Modules\Labels;

use App\Modules\Area;
use App\Modules\Labels\Http\LabelsController;
use App\Modules\Labels\Http\ParcelsController;
use App\Modules\Labels\Infrastructure\DbLabelOverrideRepository;
use App\Modules\MenuItem;
use App\Modules\Module;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Labels\LabelOverrideRepository;

/**
 * Foi colete: foaia din tiplă a fiecărui colet (cu QR), corecturile de mână și
 * printarea pe comandă sau pe cursă. Nucleul: Tms\Labels.
 */
final class LabelsModule extends Module
{
    public function id(): string
    {
        return 'labels';
    }

    public function title(): string
    {
        return 'Foi colete';
    }

    public function requires(): array
    {
        return ['planning']; // transportul de pe foaie vine din plan
    }

    public function register(Application $app): void
    {
        $app->bind(LabelOverrideRepository::class, DbLabelOverrideRepository::class);
    }

    public function routes(): void
    {
        Route::view('labels', 'labels::index', ['title' => 'Foi colete']);

        // Foile gata de printat (câte una pe colet); codul QR duce la labels/parcel/…
        Route::get('labels/order/{order}', [LabelsController::class, 'order']);
        Route::get('labels/trip/{vehicle}', [LabelsController::class, 'trip']);
        Route::get('labels/parcel/{order}/{n}', [LabelsController::class, 'parcel'])->whereNumber('n');
        Route::post('labels/parcel/{order}/{n}/preview', [LabelsController::class, 'preview'])->whereNumber('n');

        Route::prefix('api')->group(static function () {
            Route::get('parcels', [ParcelsController::class, 'index']);
            Route::get('parcels/{order}/{n}', [ParcelsController::class, 'show'])->whereNumber('n');
            Route::put('parcels/{order}/{n}', [ParcelsController::class, 'update'])->whereNumber('n');
            Route::delete('parcels/{order}/{n}', [ParcelsController::class, 'reset'])->whereNumber('n');
        });
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'labels', 'Foi colete', '<path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/>', 40, key: 'f'),
        ];
    }
}
