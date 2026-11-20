<?php

namespace Tms\Settings;

use Tms\Orders\Order;
use Tms\Transport\Carrier;
use Tms\Transport\Carriers;

/**
 * Pragurile din Setări după care se planifică (vezi Settings::DEFAULTS) și
 * transportatorii firmei. Valorile rămân cum vin din Setări (int sau float), ca
 * textele și costurile să arate la fel.
 */
final readonly class PlanningRules
{
    /** @param array<string, string> $smallByZone zonă → transportatorul comenzilor mici */
    public function __construct(
        public int|float $bigParcels,
        public int|float $bigM3,
        public int|float $maxRouteKm,
        public int|float $maxDetourKm,
        public int|float $maxDetourBigKm,
        public int|float $costPerKm,
        public Carriers $carriers,
        public array $smallByZone,
    ) {
    }

    /** @param array<string, mixed> $settings setările complete, ca array (vezi Settings::fromArray) */
    public static function fromSettings(array $settings): self
    {
        return new self(
            bigParcels: $settings['bigParcels'],
            bigM3: $settings['bigM3'],
            maxRouteKm: $settings['maxRouteKm'],
            maxDetourKm: $settings['maxDetourKm'],
            maxDetourBigKm: $settings['maxDetourBigKm'],
            costPerKm: $settings['costPerKm'],
            carriers: Carriers::fromArray($settings['carriers']),
            smallByZone: array_map('strval', $settings['smallByZone']),
        );
    }

    /** Comandă mare: multe colete, volum mare sau palet. Pleacă cu flota proprie. */
    public function isBig(Order $order): bool
    {
        return $order->parcels >= $this->bigParcels || $order->m3 >= $this->bigM3 || $order->hasPallet;
    }

    /** Prin cine pleacă o comandă mică din zona dată (primul transportator, dacă zona nu are unul). */
    public function smallCarrierFor(string $zone): Carrier
    {
        return $this->carriers->find($this->smallByZone[$zone] ?? '') ?? $this->carriers->first();
    }

    /** Cât costă comanda prin transportatorul dat; null pentru flotă (costul ei e pe km). */
    public function parcelCost(?Carrier $carrier, Order $order): int|float|null
    {
        return $carrier !== null ? $carrier->perParcel * $order->parcels : null;
    }

    /** Cât ar costa comanda prin transportatorul zonei ei. */
    public function courierCost(Order $order): int|float
    {
        return $this->smallCarrierFor($order->zone)->perParcel * $order->parcels;
    }
}
