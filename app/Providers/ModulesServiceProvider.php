<?php

namespace App\Providers;

use App\Models\Tenant;
use App\Modules\Module;
use App\Modules\Modules;
use Illuminate\Support\Facades\Blade;
use Illuminate\Support\Facades\Gate;
use Illuminate\Support\Facades\View;
use Illuminate\Support\ServiceProvider;

/**
 * Încarcă modulele din config/modules.php: legăturile lor, view-urile („planning::index”),
 * permisiunile și migrările din baza firmei. Rutele le citește routes/tenant.php,
 * iar meniul și bara de status, layout-ul.
 */
class ModulesServiceProvider extends ServiceProvider
{
    public function register(): void
    {
        $this->app->singleton(Modules::class, static fn () => new Modules(
            array_map(static fn (string $class): Module => new $class(), config('modules', [])),
            self::chosenByCompany(...),
        ));

        $modules = $this->app->make(Modules::class);
        foreach ($modules->all() as $module) {
            $module->register($this->app);
        }

        // Migrările unei firme (tenants:migrate, firmă nouă): schema comună + ale modulelor
        config(['tenancy.migration_parameters.--path' => $modules->migrationPaths(database_path('migrations/tenant'))]);
    }

    public function boot(): void
    {
        // În view-uri: @module('labels') … @endmodule, pentru linkuri spre alt modul
        Blade::if('module', fn (string $id) => $this->app->make(Modules::class)->isEnabled($id));

        foreach ($this->app->make(Modules::class)->all() as $module) {
            if (is_dir($module->path('views'))) {
                View::addNamespace($module->id(), $module->path('views'));
            }
            foreach ($module->permissions() as $ability => $check) {
                Gate::define($ability, $check);
            }
        }
    }

    /**
     * Modulele alese de firma curentă (în datele ei, în baza centrală); null = toate.
     *
     * @return list<string>|null
     */
    private static function chosenByCompany(): ?array
    {
        $tenant = tenant();
        $chosen = $tenant instanceof Tenant ? $tenant->getAttribute('modules') : null;

        return is_array($chosen) ? array_values(array_filter($chosen, 'is_string')) : null;
    }
}
