<?php

namespace App\Console\Commands;

use App\Models\Tenant;
use App\Synthetic\SyntheticData;
use DateTimeImmutable;
use Exception;
use Illuminate\Console\Command;
use Tms\Shared\Clock;

/**
 * Aduce la zi datele sintetice ale unei firme de dezvoltare (cât timp nu există date
 * reale din ERP): comenzi până acum, flotă dacă lipsește, planurile zilelor trecute
 * confirmate, expedierile cu AWB și stări. Fiecare modul pornit își aduce datele lui
 * (Module::synthetic()). Nu șterge nimic; rulată din nou, completează doar ce a trecut
 * de la ultima rulare.
 *
 *   php artisan tms:date-sintetice acme                 până acum (la prima rulare: ultimele 7 zile)
 *   php artisan tms:date-sintetice acme --zile=14       la prima rulare, de acum 14 zile
 *   php artisan tms:date-sintetice acme --pana-la="2026-11-21 12:00"
 *
 * Nu rulează în producție.
 */
class FillSyntheticData extends Command
{
    protected $signature = 'tms:date-sintetice
        {firma : identificatorul firmei}
        {--zile=7 : la prima rulare, de câte zile în urmă încep datele}
        {--pana-la= : până când (Y-m-d H:i; implicit acum)}';

    protected $description = 'Completează datele sintetice ale unei firme de dezvoltare, până acum';

    public function handle(Clock $clock): int
    {
        if ($this->laravel->isProduction()) {
            $this->error('Datele sintetice nu se pun în producție.');

            return self::FAILURE;
        }
        $tenant = Tenant::find((string) $this->argument('firma'));
        if (! $tenant instanceof Tenant) {
            $this->error("Nu există firma „{$this->argument('firma')}”.");

            return self::FAILURE;
        }
        $days = (int) $this->option('zile');
        if ($days < 1 || $days > 60) {
            $this->error('--zile: între 1 și 60.');

            return self::FAILURE;
        }
        try {
            $until = $this->option('pana-la') !== null ? new DateTimeImmutable((string) $this->option('pana-la')) : $clock->now();
        } catch (Exception) {
            $this->error('--pana-la: o dată de forma 2026-11-21 12:00.');

            return self::FAILURE;
        }

        $report = $tenant->run(static fn () => app(SyntheticData::class)->fill($until, $days, (string) $tenant->getTenantKey()));
        if ($report === []) {
            $this->info("Firma „{$tenant->getTenantKey()}” e deja la zi (până la {$until->format('d.m.Y H:i')}).");

            return self::SUCCESS;
        }
        $this->info("Firma „{$tenant->getTenantKey()}”, până la {$until->format('d.m.Y H:i')}:");
        foreach ($report as $line) {
            $this->line("  {$line}");
        }

        return self::SUCCESS;
    }
}
