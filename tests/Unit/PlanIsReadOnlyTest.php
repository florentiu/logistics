<?php

use Tests\Support\InMemory\InMemoryTms;
use Tests\TestCase;
use Tms\Fleet\Vehicle;
use Tms\Geo\Point;
use Tms\Orders\Order;
use Tms\Orders\Package;
use Tms\Planning\DayPlan;
use Tms\Planning\Plan;
use Tms\Planning\PlannedOrder;
use Tms\Planning\Trip;
use Tms\Settings\Company;
use Tms\Settings\Depot;
use Tms\Settings\PlanningRules;
use Tms\Settings\Settings;
use Tms\Transport\Method;

/**
 * Planul, odată făcut, doar se citește: cine îl primește (foile, e-Transport,
 * API-ul) nu poate muta o comandă sau schimba o cursă. Se schimbă doar în Planner,
 * prin Assignment și Route.
 *
 * @internal
 */
final class PlanIsReadOnlyTest extends TestCase
{
    use InMemoryTms;

    /** Tot ce ajunge, din DayPlan, la cel care îl primește. */
    private const PLAN_GRAPH = [
        DayPlan::class, Plan::class, Trip::class, PlannedOrder::class, Order::class, Package::class,
        Vehicle::class, Point::class, Settings::class, Company::class, Depot::class, PlanningRules::class,
    ];

    public function testEveryPartOfThePlanIsReadOnly(): void
    {
        $writable = array_values(array_filter(self::PLAN_GRAPH, static fn (string $class) => ! (new ReflectionClass($class))->isReadOnly()));

        $this->assertSame([], $writable, 'Clase din plan care se pot schimba: ' . implode(', ', $writable));
    }

    public function testNothingInAFinishedPlanCanBeChanged(): void
    {
        $day   = $this->memService()->plan();
        $order = $day->plan->orders[0];
        $trip  = current(array_filter($day->plan->trips, static fn (Trip $t) => ! $t->isEmpty()));

        $changes = [
            'metoda comenzii'       => static function () use ($order) { $order->method = Method::Curierat; },
            'mașina comenzii'       => static function () use ($order) { $order->vehicleId = 'v9'; },
            'lista comenzilor'      => static function () use ($day) { $day->plan->orders[] = $day->plan->orders[0]; },
            'opririle unei curse'   => static function () use ($trip) { array_pop($trip->stops); },
            'coletele unei comenzi' => static function () use ($order) { $order->order->packages[] = new Package(1, 1, 1, 1); },
            'setările zilei'        => static function () use ($day) { $day->settings->company->name = 'Alta'; },
        ];

        foreach ($changes as $what => $change) {
            try {
                $change();
                $this->fail("Planul s-a putut schimba: {$what}.");
            } catch (Error $e) {
                $this->assertStringContainsString('readonly', $e->getMessage(), $what);
            }
        }
        $this->assertFalse(method_exists(PlannedOrder::class, 'pickUpOnTheWay'));
    }

    public function testTripsAndTheOrderListShareTheSameResults(): void
    {
        $plan = $this->memService()->plan()->plan;
        $trip = current(array_filter($plan->trips, static fn (Trip $t) => ! $t->isEmpty()));
        $stop = $trip->stops[0];

        $this->assertSame($stop, $plan->order($stop->order->number)); // același obiect, nu o copie
        $this->assertSame($trip->vehicle->id, $stop->vehicleId);
    }
}
