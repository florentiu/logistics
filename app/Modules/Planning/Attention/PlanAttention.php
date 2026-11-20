<?php

namespace App\Modules\Planning\Attention;

use App\Attention\Attention;
use App\Attention\AttentionSource;
use App\Attention\Severity;
use Tms\Planning\PlanService;
use Tms\Planning\Trip;
use Tms\Shared\Clock;
use Tms\Transport\Method;

/**
 * Ce e de rezolvat în planul de azi, cât nu e confirmat: comenzile neplanificate,
 * cursele supraîncărcate și termenul de confirmare. În ultima oră dinainte de termen
 * (și după el) totul devine critic.
 */
final class PlanAttention implements AttentionSource
{
    /** Cu cât înainte de termen devine urgent (minute). */
    private const URGENT_BEFORE = 60;

    public function __construct(private readonly PlanService $planning, private readonly Clock $clock)
    {
    }

    public function items(): array
    {
        $day = $this->planning->plan();
        if ($day->isConfirmed() || $day->plan->orders === []) {
            return [];
        }

        $now      = $this->clock->now();
        $end      = $day->settings->planningEnd;
        [$h, $m]  = array_map('intval', explode(':', $end));
        $left     = (int) floor(($now->setTime($h, $m)->getTimestamp() - $now->getTimestamp()) / 60);
        $urgent   = $left <= self::URGENT_BEFORE;
        $items    = [];

        $open = count($day->plan->ordersWith(Method::Neplanificat));
        if ($open > 0) {
            $items[] = new Attention(
                'planning.unplanned',
                $urgent ? Severity::Critical : Severity::Warning,
                $open === 1 ? 'O comandă neplanificată' : "{$open} comenzi neplanificate",
                $urgent ? 'Trebuie rezolvate înainte de confirmare.' : "Planul de azi se confirmă până la {$end}.", // aproape de termen, termenul are rândul lui
                'planning',
            );
        }

        $overloaded = $day->plan->overloadedTrips();
        if ($overloaded !== []) {
            $items[] = new Attention(
                'planning.overloaded',
                Severity::Critical,
                count($overloaded) === 1 ? "{$overloaded[0]->vehicle->plate} e supraîncărcată" : count($overloaded) . ' curse supraîncărcate: ' . implode(', ', array_map(static fn (Trip $t) => $t->vehicle->plate, $overloaded)),
                'Mută câteva comenzi pe altă mașină sau la un transportator.',
                'planning',
            );
        }

        if ($left <= 0) {
            $items[] = new Attention('planning.deadline', Severity::Critical, 'Planul de azi nu e confirmat', "Termenul a fost la {$end}.", 'planning');
        } elseif ($urgent) {
            $items[] = new Attention('planning.deadline', Severity::Critical, "Planul de azi se confirmă până la {$end}", "Mai sunt {$left} min.", 'planning');
        }

        return $items;
    }
}
