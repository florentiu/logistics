<?php

namespace Tms\Shipping\Gateway;

use Tms\Shipping\Shipment;

/**
 * Integrarea cu un transportator (Strategy): generează AWB-ul, dă eticheta, îl
 * anulează și spune unde au ajuns coletele. Fiecare integrare (Innoship, un curier
 * cu API propriu) e o clasă care face asta; restul aplicației nu se schimbă.
 * Erorile transportatorului ajung ca GatewayException, cu un mesaj pentru oameni.
 */
interface CarrierGateway
{
    public function book(ShipmentRequest $request): Booking;

    public function label(Shipment $shipment): LabelFile;

    public function cancel(Shipment $shipment): void;

    /**
     * Unde au ajuns expedierile date (cele cu AWB), traduse în stările noastre.
     *
     * @param list<Shipment> $shipments
     *
     * @return list<TrackingUpdate>
     */
    public function track(array $shipments): array;
}
