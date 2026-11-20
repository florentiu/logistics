<?php

namespace Tms\Shipping\Gateway;

use Tms\Shipping\Shipment;

/** Ce primește un transportator ca să genereze AWB-ul: expedierea, adresele și coletele. */
final readonly class ShipmentRequest
{
    /**
     * @param list<array{l: int, w: int, h: int, kg: int|float}> $parcels în cm și kg, câte unul pe colet
     * @param string                                             $contents ce e în colete, pe scurt
     */
    public function __construct(
        public Shipment $shipment,
        public Address $from,
        public Address $to,
        public array $parcels,
        public string $contents,
    ) {
    }

    public function totalKg(): float
    {
        return (float) array_sum(array_column($this->parcels, 'kg'));
    }
}
