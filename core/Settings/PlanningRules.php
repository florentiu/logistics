<?php

namespace Tms\Settings;

use Tms\Orders\Order;
use Tms\Transport\Method;

/**
 * Pragurile din Setări după care se planifică (vezi Settings::DEFAULTS).
 * Valorile rămân cum vin din Setări (int sau float), ca textele și costurile
 * să arate la fel.
 */
final readonly class PlanningRules
{
    /**
     * @param array<string, int|float> $ratePerParcel metodă → lei pe colet
     * @param array<string, Method>    $smallByZone   zonă → pe unde pleacă o comandă mică
     */
    public function __construct(
        public int|float $bigParcels,
        public int|float $bigM3,
        public int|float $maxRouteKm,
        public int|float $maxDetourKm,
        public int|float $maxDetourBigKm,
        public int|float $costPerKm,
        public array $ratePerParcel,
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
            ratePerParcel: array_map(static fn (array $rate) => $rate['perParcel'], $settings['rates']),
            smallByZone: array_map(static fn ($method) => Method::tryFrom((string) $method) ?? Method::Platforma, $settings['smallByZone']),
        );
    }

    /** Comandă mare: multe colete, volum mare sau palet. Pleacă cu flota proprie. */
    public function isBig(Order $order): bool
    {
        return $order->parcels >= $this->bigParcels || $order->m3 >= $this->bigM3 || $order->hasPallet;
    }

    /** Pe unde pleacă o comandă mică din zona dată (platforma, dacă zona nu e în Setări). */
    public function smallMethodFor(string $zone): Method
    {
        return $this->smallByZone[$zone] ?? Method::Platforma;
    }

    /** Cât costă comanda prin metoda dată; null pentru flotă (costul ei e pe km). */
    public function parcelCost(Method $method, Order $order): int|float|null
    {
        $rate = $this->ratePerParcel[$method->value] ?? null;

        return $rate === null ? null : $rate * $order->parcels;
    }

    /** Cât ar costa comanda prin curierul zonei ei. */
    public function courierCost(Order $order): int|float
    {
        return $this->parcelCost($this->smallMethodFor($order->zone), $order) ?? 0;
    }
}
