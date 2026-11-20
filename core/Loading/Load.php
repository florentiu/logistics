<?php

namespace Tms\Loading;

use Tms\Fleet\Vehicle;
use Tms\Transport\Method;

/**
 * O încărcătură din planul confirmat al unei zile: cursa unei mașini din flotă sau tot
 * ce pleacă printr-un transportator. Comenzile mașinii sunt în ordinea încărcării:
 * ultima oprire intră prima în mașină, ca prima livrare să fie la ușă.
 */
final readonly class Load
{
    /** @param list<LoadOrder> $orders în ordinea încărcării */
    public function __construct(
        public string $planDate,
        public string $key,
        public string $title,
        public ?Vehicle $vehicle,
        public array $orders,
        public ?Loaded $loaded = null,
    ) {
    }

    /** Cheia cursei unei mașini („flota:7”); a unui transportator e cheia lui („platforma”). */
    public static function vehicleKey(string $vehicleId): string
    {
        return Method::Flota->value . ':' . $vehicleId;
    }

    /** E cursa unei mașini din flotă (nu un transportator)? */
    public function isFleet(): bool
    {
        return str_starts_with($this->key, Method::Flota->value . ':');
    }

    public function status(): LoadStatus
    {
        return match (true) {
            $this->loaded !== null  => LoadStatus::Loaded,
            $this->waiting() !== [] => LoadStatus::Picking,
            default                 => LoadStatus::Ready,
        };
    }

    /** @return list<LoadOrder> comenzile care nu se pot încă încărca (neculese) */
    public function waiting(): array
    {
        return array_values(array_filter($this->orders, static fn (LoadOrder $o) => ! $o->isReady()));
    }

    public function parcels(): int
    {
        return array_sum(array_map(static fn (LoadOrder $o) => count($o->order->packages), $this->orders));
    }
}
