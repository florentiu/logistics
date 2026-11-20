<?php

namespace App\Console\Commands;

use App\Models\Tenant;
use App\Modules\Module;
use App\Modules\Modules;
use Illuminate\Console\Command;

/**
 * Modulele unei firme: le arată, le pornește sau le oprește. Alegerea stă în datele
 * firmei, în baza centrală; o firmă nouă are toate modulele.
 *
 *   php artisan tms:module acme
 *   php artisan tms:module acme --opreste=history --opreste=etransport
 *   php artisan tms:module acme --porneste=labels   (pornește și ce îi trebuie)
 *   php artisan tms:module acme --toate
 */
class CompanyModules extends Command
{
    protected $signature = 'tms:module
        {firma : identificatorul firmei (ca la tms:firma)}
        {--porneste=* : modulele de pornit (cu tot ce le trebuie)}
        {--opreste=* : modulele de oprit}
        {--toate : pornește toate modulele}';

    protected $description = 'Arată, pornește sau oprește modulele unei firme';

    public function handle(Modules $modules): int
    {
        $tenant = Tenant::find($this->argument('firma'));
        if (! $tenant instanceof Tenant) {
            $this->error('Nu există firma „' . $this->argument('firma') . '”.');

            return self::FAILURE;
        }

        $optional = array_values(array_map(static fn (Module $m) => $m->id(), array_filter($modules->all(), static fn (Module $m) => $m->optional())));
        $on       = array_values(array_map('strval', (array) $this->option('porneste')));
        $off      = array_values(array_map('strval', (array) $this->option('opreste')));
        $unknown  = array_diff([...$on, ...$off], $optional);
        if ($unknown) {
            $this->error('Module necunoscute sau care nu se pot opri: ' . implode(', ', $unknown) . '. Modulele: ' . implode(', ', $optional) . '.');

            return self::FAILURE;
        }

        if ($this->option('toate')) {
            $tenant->setAttribute('modules', null);
            $tenant->save();
        } elseif ($on || $off) {
            $current = $tenant->getAttribute('modules');
            $chosen  = is_array($current) ? array_values(array_filter($current, 'is_string')) : $optional;
            foreach ($on as $id) {
                $chosen = [...$chosen, ...$this->withRequirements($modules, $id)];
            }
            $chosen = array_values(array_intersect($optional, array_diff($chosen, $off))); // ordinea din config
            $tenant->setAttribute('modules', $chosen === $optional ? null : $chosen);
            $tenant->save();
        }

        $rows = $tenant->run(static fn () => array_map(static fn (Module $m) => [
            $m->id(),
            $m->title(),
            $modules->isEnabled($m->id()) ? 'pornit' : 'oprit',
            $m->optional() ? implode(', ', $m->requires()) : '(mereu pornit)',
        ], $modules->all()));
        $this->table(['Modul', 'Nume', 'Stare', 'Are nevoie de'], $rows);

        return self::SUCCESS;
    }

    /** @return list<string> modulul și, pe rând, tot de ce are nevoie */
    private function withRequirements(Modules $modules, string $id): array
    {
        $ids = [$id];
        foreach ($modules->get($id)->requires() as $required) {
            $ids = [...$ids, ...$this->withRequirements($modules, $required)];
        }

        return $ids;
    }
}
