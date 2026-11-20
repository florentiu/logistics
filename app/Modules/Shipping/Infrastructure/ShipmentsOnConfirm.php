<?php

namespace App\Modules\Shipping\Infrastructure;

use App\Modules\Modules;
use Tms\Planning\DayPlan;
use Tms\Planning\PlanObserver;
use Tms\Shipping\ShippingService;

/**
 * Observatorul înscris la planificare: la confirmarea planului face expedierile, dar
 * numai pentru firmele care au modulul Expedieri pornit.
 */
final readonly class ShipmentsOnConfirm implements PlanObserver
{
    public function __construct(private Modules $modules, private ShippingService $shipping)
    {
    }

    public function confirmed(DayPlan $day): void
    {
        if ($this->modules->isEnabled('shipping')) {
            $this->shipping->confirmed($day);
        }
    }
}
