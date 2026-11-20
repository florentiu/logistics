<?php

namespace Tms\Loading;

use Tms\Orders\Order;
use Tms\Warehouse\Pick;
use Tms\Warehouse\PickStatus;

/** O comandă a unei încărcături: a câta oprire e (la flotă) și lista ei de culegere, dacă are. */
final readonly class LoadOrder
{
    public function __construct(
        public Order $order,
        public ?int $stop,
        public ?Pick $pick,
    ) {
    }

    /** Are ceva de luat din depozit (produse cu cod)? Altfel se încarcă așa cum e. */
    public function fromWarehouse(): bool
    {
        return $this->order->products() !== [];
    }

    /** Se poate încărca: e culeasă (sau încărcată deja) ori nu are nimic de cules. */
    public function isReady(): bool
    {
        return ! $this->fromWarehouse() || in_array($this->pick?->status, [PickStatus::Picked, PickStatus::Loaded], true);
    }

    /** Unde e, pentru oameni: starea listei de culegere sau de ce nu are una. */
    public function state(): string
    {
        if (! $this->fromWarehouse()) {
            return 'Fără produse din depozit';
        }

        return $this->pick?->status->title() ?? 'Fără listă de culegere';
    }

    /** Culoarea stării: danger (fără listă), warning (de cules), accent (la expediere), success (încărcată) sau neutră. */
    public function tone(): string
    {
        if (! $this->fromWarehouse()) {
            return '';
        }

        return match ($this->pick?->status) {
            null               => 'danger',
            PickStatus::Open   => 'warning',
            PickStatus::Picked => 'accent',
            PickStatus::Loaded => 'success',
        };
    }
}
