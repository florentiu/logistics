<?php

namespace App\Modules\Platform;

use App\Appearance\Appearance;
use App\Http\Controllers\Api\AppearanceController;
use App\Http\Controllers\Api\SettingsController;
use App\Http\Controllers\CompanyLogoController;
use App\Infrastructure\DbSecrets;
use App\Infrastructure\DbSettingsRepository;
use App\Infrastructure\LaravelCurrentUser;
use App\Infrastructure\LaravelHttpClient;
use App\Infrastructure\LaravelHttpTransport;
use App\Infrastructure\LaravelUrlGenerator;
use App\Infrastructure\LogoFiles;
use App\Models\User;
use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Platform\Http\AttentionController;
use App\Modules\Platform\Http\HomeController;
use App\Modules\Platform\Http\SearchController;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Database\ConnectionInterface;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Route;
use Tms\Routing\HttpClient;
use Tms\Settings\SettingsRepository;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;
use Tms\Shared\HttpTransport;
use Tms\Shared\Secrets;
use Tms\Shared\SystemClock;
use Tms\Shared\UrlGenerator;

/**
 * Platforma: ce are orice firmă, oricare i-ar fi modulele. Pagina principală,
 * căutarea și excepțiile din bara de sus, Setările, Aspectul, logo-ul firmei,
 * utilizatorul curent și adaptoarele comune (baza firmei, ceasul, HTTP, adresele).
 * Nu poate fi oprită.
 */
final class PlatformModule extends Module
{
    public function id(): string
    {
        return 'platform';
    }

    public function title(): string
    {
        return 'Platformă';
    }

    public function optional(): bool
    {
        return false;
    }

    public function register(Application $app): void
    {
        // Baza de date e mereu conexiunea curentă: în paginile unei firme, baza firmei
        $app->bind(ConnectionInterface::class, static fn () => DB::connection());
        $app->bind(SettingsRepository::class, DbSettingsRepository::class);
        $app->bind(CurrentUser::class, LaravelCurrentUser::class); // cine apare în istoric
        $app->bind(HttpClient::class, LaravelHttpClient::class);
        $app->bind(HttpTransport::class, LaravelHttpTransport::class); // integrări (transportatori, ERP)
        $app->bind(Secrets::class, DbSecrets::class);                // chei API, criptate
        $app->bind(UrlGenerator::class, LaravelUrlGenerator::class);
        $app->singleton(Clock::class, SystemClock::class);

        // Aspectul: comun pe cerere (îl citesc layout-ul, meniul și paginile)
        $app->scoped(Appearance::class, static fn () => new Appearance(new DbSettingsRepository(DB::connection(), 'appearance')));
        $app->singleton(LogoFiles::class);
    }

    public function routes(): void
    {
        Route::get('/', HomeController::class);
        Route::view('settings', 'setari.index', ['title' => 'Setări']);
        Route::view('appearance', 'aspect.index', ['title' => 'Aspect']);
        Route::get('company-logo', CompanyLogoController::class); // logo-ul firmei (încărcat din Setări)

        Route::prefix('api')->group(static function () {
            Route::get('search', SearchController::class);       // căutarea din bara de sus (Ctrl K), în modulele pornite
            Route::get('attention', AttentionController::class); // ce e de rezolvat acum (excepțiile, panoul principal)
            Route::get('settings', [SettingsController::class, 'show']);
            Route::get('appearance', [AppearanceController::class, 'show']);
            Route::post('appearance/preview', [AppearanceController::class, 'preview']);

            Route::middleware('permission:setari.schimba')->group(static function () {
                Route::put('settings', [SettingsController::class, 'update']);
                Route::delete('settings', [SettingsController::class, 'reset']);
                Route::post('settings/logo', [SettingsController::class, 'uploadLogo']);
                Route::delete('settings/logo', [SettingsController::class, 'deleteLogo']);
                Route::put('appearance', [AppearanceController::class, 'update']);
                Route::delete('appearance', [AppearanceController::class, 'reset']);
            });
        });
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Administration, 'settings', 'Setări', '<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/>', 10, key: 's'),
            new MenuItem(Area::Administration, 'appearance', 'Aspect', '<path d="M3 3h8v8H3zM13 3h8v8h-8zM3 13h8v8H3z"/><path d="M13 17h8M17 13v8"/>', 20),
        ];
    }

    public function permissions(): array
    {
        return [
            'setari.schimba' => static fn (User $user) => $user->isAdmin(), // Setări, Aspect, logo: doar administratorul
        ];
    }
}
