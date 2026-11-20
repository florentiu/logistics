<?php

use Tests\Support\InMemory\InMemoryTms;
use Tests\TestCase;
use Tms\Planning\PlannedOrder;
use Tms\Planning\TransportLookup;
use Tms\Transport\Carrier;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Unde pleacă o comandă oarecare: din planul de azi, mâine, dintr-un plan
 * confirmat sau necunoscut (ziua de test: 18.11.2026, 17:00).
 *
 * @internal
 */
final class TransportLookupTest extends TestCase
{
    use InMemoryTms;

    private const OLD = 'CMD-30001'; // primită pe 12.11: nu e în planul de azi

    public function testEachOrderGetsWhatWeKnowAboutIt(): void
    {
        $day   = $this->memService()->plan();
        $today = $day->plan->orders[0];
        $late  = $day->tomorrow[0]->number; // intrată azi după ora limită
        $this->confirm(self::OLD, 'platforma', 'Mutată manual');

        $found = $this->lookup()->find($day, [$today->order->number, $late, self::OLD, 'CMD-99999']);

        $this->assertSame([$today->lane(), $today->reason], [$found[$today->order->number]->key(), $found[$today->order->number]->reason]);
        $this->assertSame([true, 'maine', 'Intrată după 16:00 → planul de mâine'], [$found[$late]->tomorrow, $found[$late]->key(), $found[$late]->reason]);
        $this->assertSame([Method::Curierat, 'platforma', 'Platformă curierat', 'Mutată manual'], [$found[self::OLD]->method, $found[self::OLD]->key(), $found[self::OLD]->label(), $found[self::OLD]->reason]);
        $this->assertSame([false, null, 'Planul zilei nu a fost confirmat'], [$found['CMD-99999']->isKnown(), $found['CMD-99999']->key(), $found['CMD-99999']->reason]);
    }

    public function testTodaysPlanWinsOverAnOldConfirmation(): void
    {
        $day   = $this->memService()->plan();
        $today = $day->plan->orders[0];
        $other = $today->lane() === 'curier' ? 'platforma' : 'curier';
        $this->confirm($today->order->number, $other, 'confirmare veche');

        $this->assertSame($today->lane(), $this->lookup()->find($day, [$today->order->number])[$today->order->number]->key());
        $this->assertNotContains($today->order->number, $this->lookup()->numbersWith($day, $other));
    }

    public function testFilterByMethodOrTomorrow(): void
    {
        $day = $this->memService()->plan();
        $this->confirm(self::OLD, 'platforma', 'Mutată manual');

        $platforma = $this->lookup()->numbersWith($day, 'platforma');
        $this->assertSame($day->plan->numbersIn('platforma'), array_slice($platforma, 0, -1)); // întâi planul de azi
        $this->assertSame(self::OLD, end($platforma));                                            // apoi cele confirmate

        $this->assertSame(array_map(static fn ($o) => $o->number, $day->tomorrow), $this->lookup()->numbersWith($day, OrderTransport::TOMORROW));
        $this->assertSame([], $this->lookup()->numbersWith($day, 'xyz'));
    }

    private function lookup(): TransportLookup
    {
        return new TransportLookup($this->memPlans);
    }

    /** O zi trecută, confirmată, cu o singură comandă, în coloana dată („flota”, „platforma” …). */
    private function confirm(string $number, string $lane, string $reason): void
    {
        $method    = Method::tryFrom($lane) ?? Method::Curierat;
        $confirmed = new PlannedOrder(
            order: $this->memOrders->find($number),
            method: $method,
            carrier: $method === Method::Curierat ? new Carrier($lane, $lane, 0) : null,
            reason: $reason,
            km: 0,
            big: false,
            manual: true,
            pinnedVehicle: null,
            vehicleId: null,
            stop: null,
            onTheWay: false,
            detour: null,
            cost: 0,
        );
        $this->memPlans->saveSnapshot('2026-11-12', new DateTimeImmutable('2026-11-12 18:40:00'), [$confirmed]);
    }
}
