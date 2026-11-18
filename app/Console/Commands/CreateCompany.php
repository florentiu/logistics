<?php

namespace App\Console\Commands;

use App\Models\Tenant;
use Database\Seeders\TenantDatabaseSeeder;
use Illuminate\Console\Command;
use Illuminate\Support\Facades\Artisan;

/**
 * Înrolează o firmă: baza ei de date (tms_firma_<id>), migrările, domeniul și,
 * la cerere, datele demo.
 *
 *   php artisan tms:firma demo "Firma Demo SRL" --demo
 *   php artisan tms:firma acme "Acme Logistic SRL" --domain=acme.platforma.ro
 */
class CreateCompany extends Command
{
    protected $signature = 'tms:firma
        {id : identificatorul scurt (litere mici, cifre, liniuță): apare în domeniu și în numele bazei}
        {name : denumirea firmei}
        {--domain= : domeniul firmei (implicit <id>.localhost)}
        {--demo : pune datele demo (flotă, comenzi, planuri)}';

    protected $description = 'Creează o firmă nouă, cu baza ei de date și domeniul ei';

    public function handle(): int
    {
        $id = (string) $this->argument('id');
        if (! preg_match('/^[a-z0-9]([a-z0-9-]{0,30}[a-z0-9])?$/', $id)) {
            $this->error('Identificatorul: litere mici, cifre și liniuță (de ex. firma-mea).');

            return self::FAILURE;
        }
        if (Tenant::find($id)) {
            $this->error("Firma „{$id}” există deja.");

            return self::FAILURE;
        }

        $domain = (string) ($this->option('domain') ?: "{$id}.localhost");
        $tenant = Tenant::create(['id' => $id, 'name' => (string) $this->argument('name')]); // creează și migrează baza
        $tenant->domains()->create(['domain' => $domain]);
        $this->info("Firma „{$tenant->name}”: baza {$tenant->database()->getName()}, domeniul {$domain}");

        if ($this->option('demo')) {
            Artisan::call('tenants:seed', ['--tenants' => [$id], '--class' => TenantDatabaseSeeder::class, '--force' => true]);
            $this->info('Datele demo sunt puse.');
        }

        return self::SUCCESS;
    }
}
