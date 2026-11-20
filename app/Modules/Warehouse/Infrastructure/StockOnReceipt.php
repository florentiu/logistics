<?php

namespace App\Modules\Warehouse\Infrastructure;

use App\Modules\Modules;
use Tms\Inbound\Arrival;
use Tms\Inbound\ReceiptObserver;
use Tms\Warehouse\WarehouseService;

/**
 * Observatorul înscris la sosiri: la recepție, marfa bună intră în stoc (în zona de
 * recepție), dar numai pentru firmele care au modulul Depozit pornit.
 */
final readonly class StockOnReceipt implements ReceiptObserver
{
    public function __construct(private Modules $modules, private WarehouseService $warehouse)
    {
    }

    public function received(Arrival $arrival): void
    {
        if ($this->modules->isEnabled('warehouse')) {
            $this->warehouse->receive($arrival);
        }
    }
}
