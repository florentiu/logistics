<?php

namespace App\Modules\Fleet;

use App\Modules\Area;
use App\Modules\Fleet\Infrastructure\DbFleetRepository;
use App\Modules\Fleet\Infrastructure\VehicleSearchSource;
use App\Modules\Fleet\Synthetic\SyntheticFleet;
use App\Modules\MenuItem;
use App\Modules\Module;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Fleet\FleetRepository;

/** Flota proprie: mașinile, încărcarea lor în 3D după cursele din plan și căutarea după număr auto. Nucleul: Tms\Fleet. */
final class FleetModule extends Module
{
    public function id(): string
    {
        return 'fleet';
    }

    public function title(): string
    {
        return 'Flotă';
    }

    public function requires(): array
    {
        return ['planning']; // încărcarea vine din cursele planului
    }

    public function register(Application $app): void
    {
        $app->bind(FleetRepository::class, DbFleetRepository::class);
    }

    public function routes(): void
    {
        Route::view('vehicles', 'fleet::index', ['title' => 'Vehicule']);
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'vehicles', 'Vehicule', '<path d="M2 5h12v11H2zM14 9h4l4 4v3h-8"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="18" r="2"/>', 45, key: 'v'),
        ];
    }

    public function search(): array
    {
        return [VehicleSearchSource::class];
    }

    public function synthetic(): array
    {
        return [SyntheticFleet::class];
    }
}
