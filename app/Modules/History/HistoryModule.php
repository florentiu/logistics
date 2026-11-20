<?php

namespace App\Modules\History;

use App\Modules\Area;
use App\Modules\History\Http\HistoryController;
use App\Modules\History\Infrastructure\DbHistoryRepository;
use App\Modules\MenuItem;
use App\Modules\Module;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\History\HistoryRepository;

/**
 * Istoricul acțiunilor: cine a mutat, a confirmat și a corectat, când. Acțiunile se
 * înregistrează mereu (din nucleu); oprit, modulul doar ascunde pagina. Nucleul: Tms\History.
 */
final class HistoryModule extends Module
{
    public function id(): string
    {
        return 'history';
    }

    public function title(): string
    {
        return 'Istoric';
    }

    public function register(Application $app): void
    {
        $app->bind(HistoryRepository::class, DbHistoryRepository::class);
    }

    public function routes(): void
    {
        Route::get('history', [HistoryController::class, 'index']);
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'history', 'Istoric', '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>', 50, key: 'i'),
        ];
    }
}
