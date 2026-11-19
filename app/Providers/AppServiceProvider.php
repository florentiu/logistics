<?php

namespace App\Providers;

use App\Appearance\Appearance;
use App\Infrastructure\DbFleetRepository;
use App\Infrastructure\DbHistoryRepository;
use App\Infrastructure\DbLabelOverrideRepository;
use App\Infrastructure\DbOrderRepository;
use App\Infrastructure\DbPlanRepository;
use App\Infrastructure\DbRoadCache;
use App\Infrastructure\DbSettingsRepository;
use App\Infrastructure\LaravelCurrentUser;
use App\Infrastructure\LaravelHttpClient;
use App\Infrastructure\LaravelUrlGenerator;
use App\Infrastructure\LogoFiles;
use App\Models\User;
use Illuminate\Database\ConnectionInterface;
use Illuminate\Pagination\Paginator;
use Illuminate\Support\Facades\Gate;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\View;
use Illuminate\Support\ServiceProvider;
use Tms\Fleet\FleetRepository;
use Tms\History\HistoryRepository;
use Tms\Labels\LabelOverrideRepository;
use Tms\Orders\OrderRepository;
use Tms\Planning\PlanRepository;
use Tms\Settings\SettingsRepository;
use Tms\Settings\SettingsStore;
use Tms\Routing\HttpClient;
use Tms\Routing\OsrmRoads;
use Tms\Routing\RoadCache;
use Tms\Routing\RoadNetwork;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;
use Tms\Shared\SystemClock;
use Tms\Shared\UrlGenerator;

/**
 * Singurul loc unde nucleul (Tms\) se leagă de Laravel: aici alegem implementările
 * interfețelor. Baza de date e mereu conexiunea curentă: în paginile unei firme,
 * baza firmei (stancl/tenancy o face conexiunea implicită).
 *
 * Interfețele se rezolvă din nou la fiecare cerere a containerului (bind), ca
 * planificarea să fie calculată pe datele firmei curente.
 */
class AppServiceProvider extends ServiceProvider
{
    public function register(): void
    {
        $this->app->bind(ConnectionInterface::class, static fn () => DB::connection());

        $this->app->bind(OrderRepository::class, DbOrderRepository::class);
        $this->app->bind(FleetRepository::class, DbFleetRepository::class);
        $this->app->bind(SettingsRepository::class, DbSettingsRepository::class); // setările firmei
        $this->app->bind(PlanRepository::class, DbPlanRepository::class);
        $this->app->bind(LabelOverrideRepository::class, DbLabelOverrideRepository::class);
        $this->app->bind(HistoryRepository::class, DbHistoryRepository::class);
        $this->app->bind(CurrentUser::class, LaravelCurrentUser::class); // cine apare în istoric
        $this->app->bind(RoadCache::class, DbRoadCache::class);
        $this->app->bind(HttpClient::class, LaravelHttpClient::class);
        $this->app->bind(UrlGenerator::class, LaravelUrlGenerator::class);
        $this->app->singleton(Clock::class, SystemClock::class);

        $this->app->bind(RoadNetwork::class, static fn ($app) => new OsrmRoads(
            (string) config('services.osrm.url'),
            $app->make(HttpClient::class),
            $app->make(RoadCache::class),
            $app->make(Clock::class),
        ));

        // Aspectul: comun pe cerere (îl citesc layout-ul, meniul și paginile)
        $this->app->scoped(Appearance::class, static fn () => new Appearance(new DbSettingsRepository(DB::connection(), 'appearance')));
        $this->app->singleton(LogoFiles::class);
    }

    public function boot(): void
    {
        // Ce poate doar administratorul firmei
        Gate::define('setari.schimba', static fn (User $user) => $user->isAdmin()); // Setări, Aspect, logo

        Paginator::defaultView('pagination.tms');

        // Firma (din Setări) pentru logo și nume, în meniu și pe pagina de autentificare
        View::composer(['partials.sidebar', 'auth.login'], static fn ($view) => $view->with('company', app(SettingsStore::class)->load()->company));
    }
}
