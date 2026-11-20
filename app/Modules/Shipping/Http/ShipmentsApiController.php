<?php

namespace App\Modules\Shipping\Http;

use App\Http\Controllers\Controller;
use Closure;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Http\Response;
use Tms\Shared\Secrets;
use Tms\Shipping\Gateway\GatewayException;
use Tms\Shipping\InvalidTransition;
use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentEvent;
use Tms\Shipping\ShipmentStatus;
use Tms\Shipping\ShippingService;

/**
 * PUT  /api/shipments/{id}/awb        {awb}            AWB scris de mână (De expediat → AWB generat)
 * POST /api/shipments/{id}/generate                    AWB generat de integrarea transportatorului
 * POST /api/shipments/{id}/status     {status, note}   altă stare, dacă drumul e permis
 * GET  /api/shipments/{id}/events                      pașii expedierii
 * POST /api/shipments/track                            întreabă transportatorii unde au ajuns coletele
 * GET  /api/shipments/webhooks                         adresele de webhook ale firmei (doar admin)
 * GET  /shipments/{id}/label                           eticheta PDF, de la transportator
 */
class ShipmentsApiController extends Controller
{
    public function awb(Request $request, ShippingService $shipping, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $shipping->book($id, (string) $request->json('awb')));
    }

    public function generate(ShippingService $shipping, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $shipping->generate($id));
    }

    public function status(Request $request, ShippingService $shipping, int $id): JsonResponse
    {
        $status = ShipmentStatus::tryFrom((string) $request->json('status'));
        if ($status === null) {
            return $this->json(['error' => 'Stare necunoscută.'], 422);
        }

        return $this->attempt(static fn () => $shipping->changeStatus($id, $status, (string) $request->json('note')));
    }

    public function events(ShippingService $shipping, int $id): JsonResponse
    {
        return $this->json(['events' => array_map(static fn (ShipmentEvent $e) => [
            'at'     => $e->at->format('Y-m-d H:i:s'),
            'status' => $e->status->title(),
            'note'   => $e->note,
            'source' => $e->source,
        ], $shipping->events($id))]);
    }

    public function track(ShippingService $shipping): JsonResponse
    {
        try {
            return $this->json(['changed' => $shipping->track()]);
        } catch (GatewayException $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }
    }

    public function label(ShippingService $shipping, int $id): Response
    {
        try {
            $file = $shipping->label($id);
        } catch (InvalidTransition|GatewayException $e) {
            abort(422, $e->getMessage());
        }

        return response($file->content, 200, ['Content-Type' => $file->contentType, 'Content-Disposition' => "inline; filename=\"{$file->filename}\""]);
    }

    /** Adresa pe care Innoship trimite stările; tokenul firmei se face la prima cerere. */
    public function webhooks(Secrets $secrets): JsonResponse
    {
        $token = $secrets->get(InnoshipWebhookController::SECRET);
        if ($token === null) {
            $token = bin2hex(random_bytes(24));
            $secrets->set(InnoshipWebhookController::SECRET, $token);
        }

        return $this->json(['innoship' => url("webhooks/innoship/{$token}")]);
    }

    /** @param Closure(): Shipment $action */
    private function attempt(Closure $action): JsonResponse
    {
        try {
            $shipment = $action();
        } catch (InvalidTransition|GatewayException $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['shipment' => [
            'id'          => $shipment->id,
            'order'       => $shipment->orderNumber,
            'status'      => $shipment->status->value,
            'awb'         => $shipment->awb,
            'trackingUrl' => $shipment->trackingUrl,
        ]]);
    }
}
