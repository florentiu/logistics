<?php

declare(strict_types=1);

use App\Http\Controllers\Api;
use App\Http\Controllers\CompanyLogoController;
use App\Http\Controllers\DeclarationsController;
use App\Http\Controllers\HistoryController;
use App\Http\Controllers\LabelsController;
use App\Http\Controllers\OrdersController;
use Illuminate\Support\Facades\Route;
use Stancl\Tenancy\Middleware\InitializeTenancyByDomain;
use Stancl\Tenancy\Middleware\PreventAccessFromCentralDomains;

/*
| Paginile și API-ul unei firme, pe domeniul ei (<firma>.localhost local).
| Baza de date e a firmei (stancl/tenancy o alege după domeniu).
| Totul cere autentificare; schimbarea setărilor și a aspectului, doar administratorul.
| Adresele sunt în engleză; textele din pagini, în română.
*/

Route::middleware(['web', InitializeTenancyByDomain::class, PreventAccessFromCentralDomains::class])->group(function () {
    Route::middleware('auth')->group(function () {
        Route::view('/', 'dashboard', ['title' => 'Panou principal']);

        // Operațiuni
        Route::get('orders', [OrdersController::class, 'index']);
        Route::view('planning', 'planificare.index', ['title' => 'Planificare']);
        Route::view('trips', 'curse.index', ['title' => 'Curse']);
        Route::view('labels', 'foi-colete.index', ['title' => 'Foi colete']);
        Route::get('history', [HistoryController::class, 'index']); // cine a mutat, confirmat, corectat

        // Flotă
        Route::view('vehicles', 'vehicule.index', ['title' => 'Vehicule']);

        // Administrare
        Route::view('settings', 'setari.index', ['title' => 'Setări']);
        Route::view('appearance', 'aspect.index', ['title' => 'Aspect']);

        // API (JSON), folosit de pagini
        Route::prefix('api')->group(function () {
            Route::get('orders', [Api\OrdersController::class, 'index']);

            Route::get('plan', [Api\PlanController::class, 'index']);
            Route::post('plan/moves', [Api\PlanController::class, 'move']);
            Route::delete('plan/moves', [Api\PlanController::class, 'clearMoves']);
            Route::post('plan/confirm', [Api\PlanController::class, 'confirm']);

            Route::get('settings', [Api\SettingsController::class, 'show']);
            Route::middleware('permission:setari.schimba')->group(function () {
                Route::put('settings', [Api\SettingsController::class, 'update']);
                Route::delete('settings', [Api\SettingsController::class, 'reset']);
                Route::post('settings/logo', [Api\SettingsController::class, 'uploadLogo']);
                Route::delete('settings/logo', [Api\SettingsController::class, 'deleteLogo']);
                Route::put('appearance', [Api\AppearanceController::class, 'update']);
                Route::delete('appearance', [Api\AppearanceController::class, 'reset']);
            });
            Route::get('appearance', [Api\AppearanceController::class, 'show']);
            Route::post('appearance/preview', [Api\AppearanceController::class, 'preview']);

            Route::get('routes', [Api\RoutesController::class, 'index']);
            Route::get('parcels', [Api\ParcelsController::class, 'index']);
            Route::get('parcels/{order}/{n}', [Api\ParcelsController::class, 'show'])->whereNumber('n');
            Route::put('parcels/{order}/{n}', [Api\ParcelsController::class, 'update'])->whereNumber('n');
            Route::delete('parcels/{order}/{n}', [Api\ParcelsController::class, 'reset'])->whereNumber('n');
        });

        // RO e-Transport: declarațiile pentru cursa unei dube
        Route::get('etransport/{vehicle}/summary', [DeclarationsController::class, 'summary']);
        Route::get('etransport/{vehicle}/xml/{order}', [DeclarationsController::class, 'xml']);
        Route::get('etransport/{vehicle}/zip', [DeclarationsController::class, 'zip']);

        // Foile din tiplă (câte una pe colet), gata de printat; codul QR duce la labels/parcel/…
        Route::get('labels/order/{order}', [LabelsController::class, 'order']);
        Route::get('labels/trip/{vehicle}', [LabelsController::class, 'trip']);
        Route::get('labels/parcel/{order}/{n}', [LabelsController::class, 'parcel'])->whereNumber('n');
        Route::post('labels/parcel/{order}/{n}/preview', [LabelsController::class, 'preview'])->whereNumber('n');

        // Logo-ul firmei (încărcat din Setări)
        Route::get('company-logo', CompanyLogoController::class);
    });
});

// Autentificarea (Fortify): login, logout — pe domeniul firmei (config/fortify.php → middleware)
require base_path('vendor/laravel/fortify/routes/routes.php');
