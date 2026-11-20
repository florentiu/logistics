<?php

namespace App\Modules\Planning;

use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Planning\Attention\PlanAttention;
use App\Modules\Planning\Http\PlanController;
use App\Modules\Planning\Http\RoutesController;
use App\Modules\Planning\Infrastructure\DbPlanRepository;
use App\Modules\Planning\Infrastructure\DbRoadCache;
use App\Modules\Planning\Synthetic\SyntheticPlanning;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Planning\PlanRepository;
use Tms\Planning\PlanService;
use Tms\Routing\HttpClient;
use Tms\Routing\OsrmRoads;
use Tms\Routing\RoadCache;
use Tms\Routing\RoadNetwork;
use Tms\Shared\Clock;

/**
 * Planificarea zilei: planul (propunere, mutări, confirmare), cursele flotei pe
 * hartă, panoul principal, rutarea și starea zilei din bara de status.
 * Nucleul: Tms\Planning și Tms\Routing.
 */
final class PlanningModule extends Module
{
    public function id(): string
    {
        return 'planning';
    }

    public function title(): string
    {
        return 'Planificare';
    }

    public function requires(): array
    {
        return ['orders'];
    }

    public function register(Application $app): void
    {
        $app->bind(PlanRepository::class, DbPlanRepository::class);
        // cine află când se confirmă planul: observatorii înscriși de module (eticheta plan.observers)
        $app->when(PlanService::class)->needs('$observers')->giveTagged('plan.observers');
        $app->bind(RoadCache::class, DbRoadCache::class);
        $app->bind(RoadNetwork::class, static fn ($app) => new OsrmRoads(
            (string) config('services.osrm.url'),
            $app->make(HttpClient::class),
            $app->make(RoadCache::class),
            $app->make(Clock::class),
        ));
    }

    public function routes(): void
    {
        Route::view('planning', 'planning::index', ['title' => 'Planificare']);
        Route::view('trips', 'planning::trips', ['title' => 'Curse']);

        Route::prefix('api')->group(static function () {
            Route::get('plan', [PlanController::class, 'index']);
            Route::post('plan/moves', [PlanController::class, 'move']);
            Route::delete('plan/moves', [PlanController::class, 'clearMoves']);
            Route::post('plan/confirm', [PlanController::class, 'confirm']);
            Route::get('routes', [RoutesController::class, 'index']);
        });
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'planning', 'Planificare', '<rect x="3" y="5" width="18" height="16"/><path d="M3 10h18M8 3v4M16 3v4"/>', 20, key: 'p'),
            new MenuItem(Area::Transport, 'trips', 'Curse', '<circle cx="6" cy="19" r="2.5"/><circle cx="18" cy="5" r="2.5"/><path d="M8.5 19H17a3.5 3.5 0 0 0 0-7H7a3.5 3.5 0 0 1 0-7h8.5"/>', 30, key: 'r'),
        ];
    }

    public function statusBar(): array
    {
        return ['planning'];
    }

    public function attention(): array
    {
        return [PlanAttention::class];
    }

    public function synthetic(): array
    {
        return [SyntheticPlanning::class];
    }

    public function home(): string
    {
        return 'planning::dashboard';
    }
}
