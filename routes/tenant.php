<?php

declare(strict_types=1);

use App\Modules\Modules;
use Illuminate\Support\Facades\Route;
use Stancl\Tenancy\Middleware\InitializeTenancyByDomain;
use Stancl\Tenancy\Middleware\PreventAccessFromCentralDomains;

/*
| Paginile și API-ul unei firme, pe domeniul ei (<firma>.localhost local).
| Baza de date e a firmei (stancl/tenancy o alege după domeniu).
| Rutele sunt ale modulelor (app/Modules/*), fiecare sub „module:<id>”: un modul
| oprit pentru firmă răspunde cu 404. Paginile și API-ul cer autentificare;
| webhook-urile (publicRoutes) nu au sesiune și își verifică singure tokenul.
| Adresele sunt în engleză; textele din pagini, în română.
*/

Route::middleware(['web', InitializeTenancyByDomain::class, PreventAccessFromCentralDomains::class])->group(function () {
    Route::middleware('auth')->group(function () {
        foreach (app(Modules::class)->all() as $module) {
            Route::middleware("module:{$module->id()}")->group(static fn () => $module->routes());
        }
    });
});

Route::middleware([InitializeTenancyByDomain::class, PreventAccessFromCentralDomains::class])->group(function () {
    foreach (app(Modules::class)->all() as $module) {
        Route::middleware("module:{$module->id()}")->group(static fn () => $module->publicRoutes());
    }
});

// Autentificarea (Fortify): login, logout — pe domeniul firmei (config/fortify.php → middleware)
require base_path('vendor/laravel/fortify/routes/routes.php');
