<?php

namespace App\Modules\Planning\Synthetic;

use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use DateTimeImmutable;
use DomainException;
use Illuminate\Contracts\Container\Container;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanRepository;
use Tms\Planning\PlanService;
use Tms\Planning\Trip;
use Tms\Transport\Method;

/**
 * Dispecerul sintetic: în fiecare zi, cu o jumătate de oră înainte de termenul de
 * confirmare, rezolvă ce a rămas (neplanificatele pleacă cu transportatorul zonei, iar
 * de pe o cursă supraîncărcată coboară ultimele opriri) și confirmă planul. Totul prin
 * PlanService, deci în istoric apar mutările și confirmarea, iar expedierile se nasc
 * din confirmare, ca în aplicație. O zi deja confirmată rămâne cum e.
 */
final class SyntheticPlanning implements SyntheticSource
{
    /** Cu cât înainte de termen confirmă (minute). */
    private const BEFORE_DEADLINE = 30;

    /** De câte ori încearcă să rezolve ziua înainte să renunțe. */
    private const ATTEMPTS = 4;

    public function __construct(private readonly PlanRepository $plans, private readonly Container $app)
    {
    }

    public function receive(Timeline $timeline): ?string
    {
        return null;
    }

    public function operate(Timeline $timeline): ?string
    {
        $deadline  = $this->app->make(PlanService::class)->settings()->planningEnd;
        $confirmed = $skipped = [];

        foreach ($timeline->days() as $day) {
            $at = self::at($day, $deadline)->modify('-' . self::BEFORE_DEADLINE . ' minutes');
            if (! $timeline->covers($at) || $day < $timeline->since->setTime(0, 0) || $this->plans->confirmedAt($day->format('Y-m-d')) !== null) {
                continue;
            }
            if ($timeline->at($at, fn (Container $app) => $this->confirm($app->make(PlanService::class)))) {
                $confirmed[] = $day->format('d.m');
            } else {
                $skipped[] = $day->format('d.m');
            }
        }

        if ($confirmed === [] && $skipped === []) {
            return null;
        }

        return 'Planificare: ' . ($confirmed ? 'confirmat ' . implode(', ', $confirmed) : 'nimic confirmat')
            . ($skipped ? '; nu s-a putut confirma ' . implode(', ', $skipped) : '');
    }

    /** Rezolvă și confirmă planul zilei de pe ceas. */
    private function confirm(PlanService $planning): bool
    {
        for ($attempt = 0; $attempt < self::ATTEMPTS; $attempt++) {
            $plan  = $planning->plan()->plan;
            $rules = $planning->settings()->rules;
            $moves = [];
            foreach ($plan->ordersWith(Method::Neplanificat) as $open) {
                $moves[$rules->smallCarrierFor($open->order->zone)->id][] = $open->order->number;
            }
            foreach ($plan->overloadedTrips() as $trip) {
                foreach (self::unload($trip) as $planned) {
                    $moves[$rules->smallCarrierFor($planned->order->zone)->id][] = $planned->order->number;
                }
            }
            if ($moves === []) {
                try {
                    $planning->confirm();

                    return true;
                } catch (DomainException) {
                    return false;
                }
            }
            foreach ($moves as $carrierId => $numbers) {
                $planning->move($numbers, MoveTarget::carrier((string) $carrierId));
            }
        }

        return false;
    }

    /**
     * Ultimele opriri de pe o cursă supraîncărcată, cât să încapă restul.
     *
     * @return list<PlannedOrder>
     */
    private static function unload(Trip $trip): array
    {
        $stops = $trip->stops;
        usort($stops, static fn (PlannedOrder $a, PlannedOrder $b) => ($b->stop ?? 0) <=> ($a->stop ?? 0));
        $m3   = $trip->m3;
        $down = [];
        foreach ($stops as $stop) {
            if ($m3 <= $trip->capacityM3) {
                break;
            }
            $down[] = $stop;
            $m3 -= $stop->order->m3;
        }

        return $down;
    }

    private static function at(DateTimeImmutable $day, string $time): DateTimeImmutable
    {
        [$h, $m] = array_map('intval', explode(':', $time));

        return $day->setTime($h, $m);
    }
}
