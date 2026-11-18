<?php

use Tests\TestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\MovableClock;
use Tms\Planning\Method;
use Tms\Planning\OrderTransport;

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

        $service->move($open, 'curier');
        $confirmed = $service->confirm();

        $this->assertSame(self::NOW, $confirmed->confirmedAt->format('Y-m-d H:i:s'));
        $this->assertSame(['method' => 'curier', 'reason' => 'Mutată manual'], $service->transportFor([$open[0]])[$open[0]]->toArray());

        // o mutare nouă face planul din nou neconfirmat
        $service->move([$open[0]], null);
        $this->assertFalse($service->plan()->isConfirmed());
    }

    public function testTransportIsTodaysMethodTomorrowOrUnknown(): void
    {
        $service = $this->memService();
        $day     = $service->plan();
        $today   = $day->plan->orders[0];
        $late    = $day->tomorrow[0]->number; // intrată după ora limită
        $found   = $service->transportFor([$today->order->number, $late, 'CMD-99999']);

        $this->assertSame([$today->method, $today->reason], [$found[$today->order->number]->method, $found[$today->order->number]->reason]);
        $this->assertSame([true, 'maine', 'Intrată după 16:00 → planul de mâine'], [$found[$late]->tomorrow, $found[$late]->key(), $found[$late]->reason]);
        $this->assertSame([false, null], [$found['CMD-99999']->isKnown(), $found['CMD-99999']->key()]);

        $this->assertSame(array_map(static fn ($o) => $o->number, $day->tomorrow), $service->numbersWith(OrderTransport::TOMORROW));
        $this->assertSame([], $service->numbersWith('xyz'));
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
