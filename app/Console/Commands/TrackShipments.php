<?php

namespace App\Console\Commands;

use App\Models\Tenant;
use App\Modules\Modules;
use Illuminate\Console\Command;
use Tms\Shipping\Gateway\GatewayException;
use Tms\Shipping\ShippingService;

/**
 * Întreabă transportatorii cu integrare unde au ajuns expedierile pe drum, pentru
 * fiecare firmă cu modulul Expedieri pornit. Rulează singură la 15 minute
 * (routes/console.php), pe lângă webhook-uri, ca să nu se piardă nicio stare.
 *
 *   php artisan tms:urmarire          toate firmele
 *   php artisan tms:urmarire acme     doar una
 */
class TrackShipments extends Command
{
    protected $signature = 'tms:urmarire {firma? : identificatorul firmei (implicit toate)}';

    protected $description = 'Actualizează stările expedierilor de la transportatori';

    public function handle(Modules $modules): int
    {
        $id      = $this->argument('firma');
        $tenants = [];
        foreach ($id !== null ? [Tenant::find($id)] : Tenant::all()->all() as $tenant) {
            if ($tenant instanceof Tenant) {
                $tenants[] = $tenant;
            }
        }
        if ($id !== null && ! $tenants) {
            $this->error("Nu există firma „{$id}”.");

            return self::FAILURE;
        }

        foreach ($tenants as $tenant) {
            $tenant->run(function () use ($modules, $tenant) {
                if (! $modules->isEnabled('shipping')) {
                    return;
                }
                try {
                    $this->info("{$tenant->getTenantKey()}: " . app(ShippingService::class)->track() . ' expedieri cu stare nouă');
                } catch (GatewayException $e) {
                    $this->warn("{$tenant->getTenantKey()}: {$e->getMessage()}");
                }
            });
        }

        return self::SUCCESS;
    }
}
