<?php

use CodeIgniter\Test\CIUnitTestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryFleet;
use Tests\Support\InMemory\InMemoryOrders;
use Tests\Support\InMemory\InMemoryPlans;
use Tests\Support\InMemory\InMemorySettings;
use Tms\Demo\DemoData;
use Tms\Planning\PlanService;
use Tms\Routing\EstimatedRoads;
use Tms\Shared\FixedClock;

/**
 * Nucleul fără bază de date și fără framework: aceleași rezultate ca prin
 * baza de date (aceeași referință ca testul de caracterizare).
 *
 * @internal
 */
final class PlanServiceTest extends CIUnitTestCase
{
    use Golden;

    private const NOW = '2026-11-18 17:00:00';

    private InMemoryPlans $plans;

    private function service(string $now = self::NOW): PlanService
    {
        $this->plans ??= new InMemoryPlans();

        return new PlanService(
            new InMemoryOrders(DemoData::orders(7, new DateTimeImmutable(self::NOW))),
            new InMemoryFleet(DemoData::FLEET),
            new InMemorySettings(),
            $this->plans,
            new EstimatedRoads(),
            new FixedClock(new DateTimeImmutable($now)),
        );
    }

    /** Aceleași mutări ca în TmsFixture::loadMoves. */
    private function moveLikeFixture(PlanService $service): void
    {
        $window = array_values(array_filter(
            DemoData::orders(7, new DateTimeImmutable(self::NOW)),
            static fn ($o) => $o['received_at'] >= '2026-11-17 16:00:00' && $o['received_at'] < '2026-11-18 16:00:00',
        ));
        usort($window, static fn ($a, $b) => $a['received_at'] <=> $b['received_at']);
        $numbers = array_column($window, 'number');

        foreach ([0 => 'platforma', 5 => 'vehicle:v2', 10 => 'neplanificat', 15 => 'flota'] as $i => $target) {
            $service->move([$numbers[$i]], $target);
        }
    }

    public function testSamePlanAsThroughTheDatabase(): void
    {
        $service = $this->service();
        $this->moveLikeFixture($service);

        $this->assertGolden('plan-cu-mutari', $service->plan());
    }

    public function testConfirmUsesTheClock(): void
    {
        $service = $this->service();
        $plan    = $service->plan();
        $open    = array_column(array_filter($plan['orders'], static fn ($o) => $o['method'] === 'neplanificat'), 'id');
        $this->assertNotEmpty($open);

        try {
            $service->confirm();
            $this->fail('Planul cu comenzi neplanificate nu trebuie confirmat.');
        } catch (DomainException $e) {
            $this->assertStringStartsWith('Mai ai ' . count($open), $e->getMessage());
        }

        $service->move($open, 'curier');
        $confirmed = $service->confirm();

        $this->assertSame(self::NOW, (new DateTimeImmutable($confirmed['confirmedAt']))->format('Y-m-d H:i:s'));
        $this->assertSame(['method' => 'curier', 'reason' => 'Mutată manual'], $service->transportFor([$open[0]])[$open[0]]);

        // o mutare nouă face planul din nou neconfirmat
        $service->move([$open[0]], null);
        $this->assertNull($service->plan()['confirmedAt']);
    }
}
