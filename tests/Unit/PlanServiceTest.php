<?php

use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\MovableClock;
use Tests\TestCase;
use Tms\Planning\MoveTarget;
use Tms\Transport\Method;

/**
 * Nucleul fără bază de date și fără framework: aceleași rezultate ca prin
 * baza de date (aceeași referință ca testul de caracterizare).
 *
 * @internal
 */
final class PlanServiceTest extends TestCase
{
    use Golden;
    use InMemoryTms;

    public function testSamePlanAsThroughTheDatabase(): void
    {
        $service = $this->memService();
        $this->moveLikeFixture($service);

        $this->assertGolden('plan-cu-mutari', $service->plan());
    }

    public function testConfirmUsesTheClock(): void
    {
        $service = $this->memService();
        $open    = $service->plan()->plan->numbers(Method::Neplanificat);
        $this->assertNotEmpty($open);

        try {
            $service->confirm();
            $this->fail('Planul cu comenzi neplanificate nu trebuie confirmat.');
        } catch (DomainException $e) {
            $this->assertStringStartsWith('Mai ai ' . count($open), $e->getMessage());
        }

        $service->move($open, MoveTarget::method(Method::Curier));
        $confirmed = $service->confirm();

        $this->assertSame(self::NOW, $confirmed->confirmedAt->format('Y-m-d H:i:s'));
        $this->assertSame([Method::Curier, 'Mutată manual'], [$confirmed->plan->order($open[0])->method, $confirmed->plan->order($open[0])->reason]);

        // o mutare nouă face planul din nou neconfirmat
        $service->move([$open[0]], null);
        $this->assertFalse($service->plan()->isConfirmed());
    }

    public function testPlanIsKeptForTheDayAndFollowsTheClockIntoTheNextOne(): void
    {
        $clock   = new MovableClock(new DateTimeImmutable(self::NOW)); // 18.11, 17:00
        $service = $this->memService($clock);
        $today   = $service->plan();

        $clock->moveTo('2026-11-18 18:30:00');
        $this->assertSame($today, $service->plan()); // aceeași zi: nu se calculează din nou

        $clock->moveTo('2026-11-19 09:00:00');
        $tomorrow = $service->plan();
        $this->assertSame('2026-11-19', $tomorrow->date);
        $this->assertSame(['2026-11-18 16:00:00', '2026-11-19 16:00:00'], [$tomorrow->from, $tomorrow->to]);
    }
}
