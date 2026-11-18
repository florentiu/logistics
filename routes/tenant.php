<?php

declare(strict_types=1);

use App\Http\Controllers\Api;
use App\Http\Controllers\CompanyLogoController;
use App\Http\Controllers\DeclarationsController;
use App\Http\Controllers\LabelsController;
use App\Http\Controllers\OrdersController;
use Illuminate\Support\Facades\Route;
use Stancl\Tenancy\Middleware\InitializeTenancyByDomain;
use Stancl\Tenancy\Middleware\PreventAccessFromCentralDomains;

/*
| Paginile și API-ul unei firme, pe domeniul ei (<firma>.localhost local).
| Baza de date e a firmei (stancl/tenancy o alege după domeniu).
| Totul cere autentificare; schimbarea setărilor și a aspectului, doar administratorul.
*/

Route::middleware(['web', InitializeTenancyByDomain::class, PreventAccessFromCentralDomains::class])->group(function () {
    Route::middleware('auth')->group(function () {
        Route::view('/', 'dashboard', ['title' => 'Panou principal']);

        // Operațiuni
        Route::get('comenzi', [OrdersController::class, 'index']);
        Route::post('comenzi/simuleaza', [OrdersController::class, 'simulate']);
        Route::view('planificare', 'planificare.index', ['title' => 'Planificare']);
        Route::view('curse', 'curse.index', ['title' => 'Curse']);
        Route::view('foi-colete', 'foi-colete.index', ['title' => 'Foi colete']);

        // Flotă
        Route::view('vehicule', 'vehicule.index', ['title' => 'Vehicule']);

        // Administrare
        Route::view('setari', 'setari.index', ['title' => 'Setări']);
        Route::view('aspect', 'aspect.index', ['title' => 'Aspect']);

        // API (JSON), folosit de pagini
        Route::prefix('api')->group(function () {
            Route::get('comenzi', [Api\OrdersController::class, 'index']);

            Route::get('plan', [Api\PlanController::class, 'index']);
            Route::post('plan/mutari', [Api\PlanController::class, 'move']);
            Route::delete('plan/mutari', [Api\PlanController::class, 'clearMoves']);
            Route::post('plan/confirmare', [Api\PlanController::class, 'confirm']);

            Route::get('setari', [Api\SettingsController::class, 'show']);
            Route::middleware('permission:setari.schimba')->group(function () {
                Route::put('setari', [Api\SettingsController::class, 'update']);
                Route::delete('setari', [Api\SettingsController::class, 'reset']);
                Route::post('setari/logo', [Api\SettingsController::class, 'uploadLogo']);
                Route::delete('setari/logo', [Api\SettingsController::class, 'deleteLogo']);
                Route::put('aspect', [Api\AppearanceController::class, 'update']);
                Route::delete('aspect', [Api\AppearanceController::class, 'reset']);
            });
            Route::get('aspect', [Api\AppearanceController::class, 'show']);
            Route::post('aspect/previzualizare', [Api\AppearanceController::class, 'preview']);

            Route::get('rute', [Api\RoutesController::class, 'index']);
            Route::get('colete', [Api\ParcelsController::class, 'index']);
            Route::get('colete/{order}/{n}', [Api\ParcelsController::class, 'show'])->whereNumber('n');
            Route::put('colete/{order}/{n}', [Api\ParcelsController::class, 'update'])->whereNumber('n');
            Route::delete('colete/{order}/{n}', [Api\ParcelsController::class, 'reset'])->whereNumber('n');

            Route::post('demo/reset', [Api\DemoController::class, 'reset'])->middleware('permission:demo.reset');
        });

        // RO e-Transport: declarațiile pentru cursa unei dube
        Route::get('etransport/{vehicle}/rezumat', [DeclarationsController::class, 'summary']);
        Route::get('etransport/{vehicle}/xml/{order}', [DeclarationsController::class, 'xml']);
        Route::get('etransport/{vehicle}/zip', [DeclarationsController::class, 'zip']);

        // Foile din tiplă (câte una pe colet), gata de printat
        Route::get('etichete/comanda/{order}', [LabelsController::class, 'order']);
        Route::get('etichete/cursa/{vehicle}', [LabelsController::class, 'trip']);
        Route::get('colet/{order}/{n}', [LabelsController::class, 'parcel'])->whereNumber('n');
        Route::post('colet/{order}/{n}/previzualizare', [LabelsController::class, 'preview'])->whereNumber('n');

        // Logo-ul firmei (încărcat din Setări)
        Route::get('logo-firma', CompanyLogoController::class);
    });
});

// Autentificarea (Fortify): login, logout — pe domeniul firmei (config/fortify.php → middleware)
require base_path('vendor/laravel/fortify/routes/routes.php');
