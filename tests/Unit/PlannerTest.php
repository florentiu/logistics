<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\BuildsOrders;
use Tms\Fleet\Vehicle;
use Tms\Planning\MoveTarget;
use Tms\Planning\Plan;
use Tms\Planning\Planner;
use Tms\Routing\DistanceMatrix;
use Tms\Settings\Depot;
use Tms\Settings\Settings;
use Tms\Transport\Method;

/**
 * Regulile planificării, câte una pe test: depozitul în București, dube de
 * 4,3 × 1,75 × 1,9 m, setările implicite, distanțe estimate.
 *
 * @internal
 */
final class PlannerTest extends TestCase
{
    use BuildsOrders;

    public function testBigOrderGoesWithTheFleetToTheEndOfATrip(): void
    {
        $plan  = $this->plan([self::order('MARE', 'Brașov', boxes: 8)]);
        $order = $plan->order('MARE');

        $this->assertSame([Method::Flota, 'v1', 1], [$order->method, $order->vehicleId, $order->stop]);
        $this->assertStringStartsWith('Comandă mare · capătul cursei', $order->reason);
        $this->assertSame('Brașov', $plan->trip('v1')->destination);
        $this->assertTrue($plan->trip('v2')->isEmpty());
    }

    public function testSmallOrderOnTheWayRidesWithTheVan(): void
    {
        $plan  = $this->plan([self::order('MARE', 'Brașov', boxes: 8), self::order('MICA', 'Ploiești')]);
        $small = $plan->order('MICA');

        $this->assertSame([Method::Flota, 'v1', true], [$small->method, $small->vehicleId, $small->onTheWay]);
        $this->assertStringStartsWith('Pe drumul spre Brașov · ocol', $small->reason);
        $this->assertSame([$small], $plan->onTheWay());
        $this->assertSame(18.0, $plan->savedOnTheWay); // Muntenia → platforma, 18 lei pe colet
    }

    public function testSmallOrderOffTheWayGoesWithTheZoneCourier(): void
    {
        $small = $this->plan([self::order('MARE', 'Brașov', boxes: 8), self::order('MICA', 'Constanța', boxes: 2)])->order('MICA');

        $this->assertSame([Method::Curier, false, 32], [$small->method, $small->onTheWay, $small->cost]); // 16 lei × 2 colete
        $this->assertSame('Comandă mică, nu e pe drumul mașinii · Dobrogea → Curier', $small->reason);
    }

    public function testDetourLimitDecidesWhoTakesASmallOrder(): void
    {
        $orders = [self::order('MARE', 'Brașov', boxes: 8), self::order('MICA', 'Pitești')];
        $detour = $this->plan($orders, settings: ['maxDetourKm' => 1000])->order('MICA')->detour;
        $this->assertGreaterThan(15, $detour); // cu limita implicită (15 km) Piteștiul nu e pe drum

        $this->assertSame(Method::Flota, $this->plan($orders, settings: ['maxDetourKm' => $detour + 1])->order('MICA')->method);
        $this->assertSame(Method::Platforma, $this->plan($orders, settings: ['maxDetourKm' => $detour - 1])->order('MICA')->method);
    }

    public function testBigOrderTooFarForOneDayStaysUnplanned(): void
    {
        $order = $this->plan([self::order('MARE', 'Timișoara', boxes: 8)])->order('MARE');

        $this->assertSame([Method::Neplanificat, null], [$order->method, $order->vehicleId]);
        $this->assertMatchesRegularExpression('/^Comandă mare la \d+ km: dus-întors trece de 800 km pe zi$/', $order->reason);
    }

    public function testBigOrdersThatNoLongerFitStayUnplanned(): void
    {
        // o dubă ia cel mult ~12,15 m³ (85%); fiecare comandă are 20 de cutii (1,92 m³)
        $orders = array_map(static fn (int $i) => self::order("MARE{$i}", 'Brașov', boxes: 20), range(1, 7));
        $plan   = $this->plan($orders, vans: 1);

        $this->assertCount(6, $plan->trip('v1')->stops);
        $this->assertSame(['MARE7'], $plan->numbers(Method::Neplanificat));
        $this->assertSame('Comandă mare: nu mai e loc în mașinile flotei', $plan->order('MARE7')->reason);
    }

    public function testDispatcherCanPutAnOrderOnAChosenVan(): void
    {
        $plan  = $this->plan([self::order('MARE', 'Brașov', boxes: 8), self::order('MICA', 'Constanța')], moves: ['MICA' => 'vehicle:v2']);
        $small = $plan->order('MICA');

        $this->assertSame([Method::Flota, 'v2', true, 'Mutată manual'], [$small->method, $small->vehicleId, $small->manual, $small->reason]);
    }

    public function testDispatcherMoveWinsOverTheRules(): void
    {
        $big = $this->plan([self::order('MARE', 'Brașov', boxes: 8)], moves: ['MARE' => 'curier'])->order('MARE');

        $this->assertSame([Method::Curier, null, 128], [$big->method, $big->vehicleId, $big->cost]); // 16 lei × 8 colete
    }

    public function testMoveToAVanThatNoLongerExistsStillGoesWithTheFleet(): void
    {
        $small = $this->plan([self::order('MARE', 'Brașov', boxes: 8), self::order('MICA', 'Ploiești')], moves: ['MICA' => 'vehicle:v9'])->order('MICA');

        $this->assertSame([Method::Flota, null, 'v1'], [$small->method, $small->pinnedVehicle, $small->vehicleId]);
    }

    public function testOverloadedVanIsReported(): void
    {
        // dispecerul pune pe o dubă mai mult decât încape: planul spune, nu ascunde
        $orders = array_map(static fn (int $i) => self::order("MARE{$i}", 'Brașov', boxes: 20), range(1, 7));
        $plan   = $this->plan($orders, moves: array_fill_keys(array_map(static fn ($o) => $o->number, $orders), 'vehicle:v1'), vans: 1);

        $this->assertSame([$plan->trip('v1')], $plan->overloadedTrips());
        $this->assertSame([], $plan->ordersWith(Method::Neplanificat));
    }

    /** @param array<string, string> $moves nr. comandă → destinație, ca în API („vehicle:v2”, „curier”) */
    private function plan(array $orders, array $moves = [], array $settings = [], int $vans = 2): Plan
    {
        $fleet   = array_map(static fn (int $i) => new Vehicle("v{$i}", "B 0{$i} TST", 'Dubă', 430, 175, 190), range(1, $vans));
        $planner = new Planner(Settings::fromArray($settings)->rules, $fleet, Depot::locate('București'), new DistanceMatrix());

        return $planner->compute($orders, array_map(MoveTarget::parse(...), $moves), new DateTimeImmutable('2026-11-18 17:00:00'));
    }
}
