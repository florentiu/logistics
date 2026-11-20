<?php

namespace App\Providers;

use App\Modules\Modules;
use App\Navigation\Navigation;
use Illuminate\Pagination\Paginator;
use Illuminate\Support\Facades\View;
use Illuminate\Support\ServiceProvider;
use Tms\Settings\SettingsStore;

/**
 * Ce e comun întregii aplicații. Legăturile dintre nucleu (Tms\) și Laravel sunt ale
 * modulelor (app/Modules/*: register()), încărcate de ModulesServiceProvider.
 */
class AppServiceProvider extends ServiceProvider
{
    public function boot(): void
    {
        Paginator::defaultView('pagination.tms');

        // Firma (din Setări) pentru logo și nume, în bara de sus, în bara de status și pe pagina de autentificare
        View::composer(['partials.shell', 'partials.statusbar', 'auth.login'], static fn ($view) => $view->with('company', app(SettingsStore::class)->load()->company));

        // Navigarea (zonele și paginile modulelor pornite): una pe pagină, pentru bara de sus și taburi (le include layout-ul)
        View::composer('layouts.admin', static fn ($view) => $view->with('navigation', app(Navigation::class)));

        // Bara de status: ce pun în ea modulele pornite (src/status/<nume>.js)
        View::composer('partials.statusbar', static fn ($view) => $view->with('statusProviders', app(Modules::class)->statusProviders()));
    }
}
