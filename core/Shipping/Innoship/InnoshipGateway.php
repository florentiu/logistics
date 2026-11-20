<?php

namespace Tms\Shipping\Innoship;

use DateTimeImmutable;
use DateTimeZone;
use Tms\Shared\HttpResponse;
use Tms\Shared\HttpTransport;
use Tms\Shipping\Gateway\Booking;
use Tms\Shipping\Gateway\CarrierGateway;
use Tms\Shipping\Gateway\GatewayException;
use Tms\Shipping\Gateway\LabelFile;
use Tms\Shipping\Gateway\ShipmentRequest;
use Tms\Shipping\Gateway\TrackingUpdate;
use Tms\Shipping\Shipment;

/**
 * Innoship (platformă de curierat, mai mulți curieri printr-un singur API), după
 * documentația lor: POST /api/Order dă AWB-ul, /api/Label eticheta PDF, DELETE
 * /api/Order îl anulează, iar urmărirea e pe query.innoship.com. Autentificarea:
 * antetele X-Api-Key și api-version.
 */
final readonly class InnoshipGateway implements CarrierGateway
{
    private const VERSION = '1.0';

    public function __construct(private HttpTransport $http, private InnoshipConfig $config)
    {
    }

    public function book(ShipmentRequest $request): Booking
    {
        $order    = $request->shipment->orderNumber;
        $response = $this->http->send('POST', "{$this->config->apiUrl}/api/Order", $this->headers(), array_filter([
            'serviceId'              => $this->config->serviceId,
            'courierId'              => $this->config->courierId,
            'shipmentDate'           => $request->shipment->planDate,
            'externalClientLocation' => $this->config->location,
            'externalOrderId'        => $order,
            'payment'                => 'Sender',
            'addressTo'              => [
                'name'          => $request->to->name,
                'contactPerson' => $request->to->contact,
                'country'       => $request->to->country,
                'countyName'    => $request->to->county,
                'localityName'  => $request->to->city,
                'addressText'   => $request->to->street,
                'postalCode'    => $request->to->postalCode,
                'phone'         => $request->to->phone,
                'email'         => $request->to->email,
            ],
            'content' => [
                'parcelsCount' => count($request->parcels),
                'totalWeight'  => round($request->totalKg(), 2),
                'contents'     => $request->contents,
                'parcels'      => array_map(static fn (array $p, int $i) => [
                    'sequenceNo' => $i + 1,
                    'size'       => ['width' => $p['w'], 'height' => $p['h'], 'length' => $p['l']],
                    'weight'     => $p['kg'],
                    'type'       => 'Parcel',
                    'reference1' => sprintf('%s-%02d', $order, $i + 1),
                ], $request->parcels, array_keys($request->parcels)),
            ],
            'extra' => ['reference1' => $order],
        ], static fn ($value) => $value !== null));

        $data = $this->expect($response, 'Innoship nu a generat AWB-ul');
        $awb  = is_array($data) ? (string) ($data['courierShipmentId'] ?? '') : '';
        if ($awb === '') {
            throw new GatewayException('Innoship nu a trimis AWB-ul în răspuns.');
        }

        return new Booking(
            awb: $awb,
            trackingUrl: is_string($data['trackPageUrl'] ?? null) ? $data['trackPageUrl'] : null,
            externalRef: isset($data['courier']) ? (string) $data['courier'] : null,
        );
    }

    public function label(Shipment $shipment): LabelFile
    {
        $query = http_build_query(['type' => 'PDF', 'format' => 'A6', 'useFile' => 'true', 'externalLocationId' => $this->config->location]);
        $response = $this->http->send('GET', "{$this->config->apiUrl}/api/Label/by-courier/{$this->courier($shipment)}/awb/{$shipment->awb}?{$query}", $this->headers('application/pdf'));
        $this->expect($response, 'Innoship nu a dat eticheta');

        return new LabelFile($response->body, $response->contentType !== '' ? $response->contentType : 'application/pdf', "awb-{$shipment->awb}.pdf");
    }

    public function cancel(Shipment $shipment): void
    {
        $data = $this->expect(
            $this->http->send('DELETE', "{$this->config->apiUrl}/api/Order/{$this->courier($shipment)}/awb/{$shipment->awb}", $this->headers()),
            'Innoship nu a anulat AWB-ul',
        );
        if (is_array($data) && ($data['success'] ?? true) === false) {
            throw new GatewayException('Innoship nu a anulat AWB-ul: ' . (is_string($data['message'] ?? null) ? $data['message'] : 'fără motiv.'));
        }
    }

    public function track(array $shipments): array
    {
        $byCourier = [];
        foreach ($shipments as $shipment) {
            if ($shipment->awb !== null && $shipment->externalRef !== null) {
                $byCourier[$shipment->externalRef][] = $shipment->awb;
            }
        }

        $updates = [];
        foreach ($byCourier as $courier => $awbs) {
            foreach (array_chunk($awbs, 200) as $chunk) { // cel mult 200 de AWB-uri pe cerere
                $data = $this->expect(
                    $this->http->send('POST', "{$this->config->queryUrl}/api/Track/by-awb/with-return", $this->headers(), ['courier' => (int) $courier, 'awbList' => $chunk]),
                    'Innoship nu a dat urmărirea',
                );
                array_push($updates, ...self::updatesFrom(is_array($data) ? $data : []));
            }
        }

        return $updates;
    }

    /**
     * Stările din răspunsul de urmărire sau din webhook (aceeași formă: o listă cu
     * shipmentAwb, currentStatusId, currentStatus, history). Ce nu se poate traduce
     * se lasă deoparte.
     *
     * @param array<array-key, mixed> $items
     *
     * @return list<TrackingUpdate>
     */
    public static function updatesFrom(array $items): array
    {
        $updates = [];
        foreach ($items as $item) {
            if (! is_array($item) || ! is_scalar($item['shipmentAwb'] ?? null) || ! is_numeric($item['currentStatusId'] ?? null)) {
                continue;
            }
            $status = InnoshipStatus::toStatus((int) $item['currentStatusId']);
            if ($status === null) {
                continue;
            }
            $history = is_array($item['history'] ?? null) ? $item['history'] : [];
            $last    = end($history);
            $updates[] = new TrackingUpdate(
                awb: (string) $item['shipmentAwb'],
                status: $status,
                at: self::date(is_array($last) ? ($last['eventDate'] ?? null) : null),
                note: is_string($item['currentStatus'] ?? null) ? $item['currentStatus'] : '',
            );
        }

        return $updates;
    }

    /** @return array<string, string> */
    private function headers(string $accept = 'application/json'): array
    {
        return ['X-Api-Key' => $this->config->apiKey, 'api-version' => self::VERSION, 'Accept' => $accept];
    }

    /** Curierul ales de Innoship la generarea AWB-ului (sau cel din configurare). */
    private function courier(Shipment $shipment): string
    {
        $courier = $shipment->externalRef ?? ($this->config->courierId !== null ? (string) $this->config->courierId : null);
        if ($courier === null || $shipment->awb === null) {
            throw new GatewayException('Expedierea nu are un AWB Innoship.');
        }

        return $courier;
    }

    /** Corpul răspunsului dacă e 2xx, altfel GatewayException cu motivul spus de Innoship. */
    private function expect(HttpResponse $response, string $what): mixed
    {
        if ($response->ok()) {
            return $response->json();
        }
        if ($response->status === 0) {
            throw new GatewayException("{$what}: serverul nu răspunde. Încearcă din nou.");
        }
        if ($response->status === 401 || $response->status === 403) {
            throw new GatewayException("{$what}: cheia API nu e acceptată. Verifică-o în Setări → Transportatori.");
        }
        $data   = $response->json();
        $reason = is_array($data) ? ($data['message'] ?? $data['title'] ?? $data['error'] ?? null) : null;
        if (is_array($data) && is_array($data['errors'] ?? null)) {
            $reason = implode(' ', array_map(static fn ($e) => is_array($e) ? implode(' ', array_map('strval', $e)) : (string) $e, $data['errors']));
        }

        throw new GatewayException("{$what}" . (is_string($reason) && $reason !== '' ? ": {$reason}" : " (eroare {$response->status})."));
    }

    /**
     * Data evenimentului (yyyy-MM-ddTHH:mm:ssZ, în UTC), trecută în ora aplicației; null
     * dacă lipsește: atunci contează ora primirii.
     */
    private static function date(mixed $value): ?DateTimeImmutable
    {
        if (! is_string($value) || $value === '') {
            return null;
        }
        $date = DateTimeImmutable::createFromFormat(DATE_ATOM, $value) ?: DateTimeImmutable::createFromFormat('Y-m-d\TH:i:s.uP', $value);

        return $date ? $date->setTimezone(new DateTimeZone(date_default_timezone_get())) : null;
    }
}
