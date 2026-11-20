<?php

namespace App\Modules\Shipping;

use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Shipping\Attention\ShipmentAttention;
use App\Modules\Shipping\Http\InnoshipWebhookController;
use App\Modules\Shipping\Http\ShipmentsApiController;
use App\Modules\Shipping\Http\ShipmentsController;
use App\Modules\Shipping\Infrastructure\DbShipmentRepository;
use App\Modules\Shipping\Infrastructure\ShipmentSearchSource;
use App\Modules\Shipping\Synthetic\SyntheticShipping;
use App\Modules\Shipping\Infrastructure\ShipmentsOnConfirm;
use Illuminate\Contracts\Foundation\Application;
use Illuminate\Support\Facades\Route;
use Tms\Shared\HttpTransport;
use Tms\Shared\Secrets;
use Tms\Shipping\Gateway\GatewayException;
use Tms\Shipping\Gateway\Gateways;
use Tms\Shipping\Innoship\InnoshipConfig;
use Tms\Shipping\Innoship\InnoshipGateway;
use Tms\Shipping\ShipmentRepository;
use Tms\Transport\Carrier;

/**
 * Expedieri: comenzile trimise prin transportatori, din planul confirmat, cu AWB și
 * stări (meniul de stări), căutate și după AWB. Se înscrie la planificare ca observator
 * al confirmării și aduce integrările transportatorilor (Innoship). Nucleul: Tms\Shipping.
 */
final class ShippingModule extends Module
{
    public function id(): string
    {
        return 'shipping';
    }

    public function title(): string
    {
        return 'Expedieri';
    }

    public function requires(): array
    {
        return ['planning'];
    }

    public function register(Application $app): void
    {
        $app->bind(ShipmentRepository::class, DbShipmentRepository::class);
        $app->tag([ShipmentsOnConfirm::class], 'plan.observers'); // la confirmarea planului: expedierile

        // Integrările transportatorilor: cheia din Setări („innoship”) → adaptorul. O integrare nouă = încă o intrare.
        $app->bind(Gateways::class, static fn ($app) => new Gateways([
            'innoship' => static fn (Carrier $carrier) => new InnoshipGateway($app->make(HttpTransport::class), new InnoshipConfig(
                apiKey: $app->make(Secrets::class)->get($carrier->secretKey()) ?? throw new GatewayException("{$carrier->name}: lipsește cheia API Innoship (Setări → Transportatori)."),
                location: (string) ($carrier->options['location'] ?? ''),
                courierId: ($carrier->options['courierId'] ?? '') !== '' ? (int) $carrier->options['courierId'] : null,
                serviceId: max(1, (int) ($carrier->options['serviceId'] ?? 1)),
                apiUrl: (string) config('services.innoship.api_url'),
                queryUrl: (string) config('services.innoship.query_url'),
            )),
        ]));
    }

    public function routes(): void
    {
        Route::get('shipments', [ShipmentsController::class, 'index']);
        Route::get('shipments/{id}/label', [ShipmentsApiController::class, 'label'])->whereNumber('id'); // PDF, în tab nou

        Route::prefix('api/shipments')->group(static function () {
            Route::post('track', [ShipmentsApiController::class, 'track']);
            Route::get('webhooks', [ShipmentsApiController::class, 'webhooks'])->middleware('permission:setari.schimba');
            Route::prefix('{id}')->whereNumber('id')->group(static function () {
                Route::put('awb', [ShipmentsApiController::class, 'awb']);
                Route::post('generate', [ShipmentsApiController::class, 'generate']);
                Route::post('status', [ShipmentsApiController::class, 'status']);
                Route::get('events', [ShipmentsApiController::class, 'events']);
            });
        });
    }

    public function publicRoutes(): void
    {
        // Innoship trimite aici stările (adresa, cu tokenul firmei, se pune în contul Innoship)
        Route::post('webhooks/innoship/{token}', InnoshipWebhookController::class);
    }

    public function menu(): array
    {
        return [
            new MenuItem(Area::Transport, 'shipments', 'Expedieri', '<path d="M3 7l9-4 9 4v10l-9 4-9-4z"/><path d="M3 7l9 4 9-4M12 11v10"/>', 35, key: 'e'),
        ];
    }

    public function search(): array
    {
        return [ShipmentSearchSource::class];
    }

    public function attention(): array
    {
        return [ShipmentAttention::class];
    }

    public function synthetic(): array
    {
        return [SyntheticShipping::class];
    }
}
