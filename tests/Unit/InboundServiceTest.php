<?php

use Tests\Support\FixedUser;
use Tests\Support\InMemory\InMemoryArrivals;
use Tests\Support\InMemory\InMemoryHistory;
use Tests\TestCase;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\History;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalNotFound;
use Tms\Inbound\InboundRules;
use Tms\Inbound\InboundService;
use Tms\Inbound\InvalidArrivalStep;
use Tms\Shared\Actor;
use Tms\Shared\FixedClock;

/**
 * Pașii sosirilor, în memorie: rampele (câte are depozitul, una ocupată nu primește
 * alt camion) și istoricul fiecărui pas, pe numele celui care l-a făcut.
 *
 * @internal
 */
final class InboundServiceTest extends TestCase
{
    private InMemoryArrivals $arrivals;

    private InMemoryHistory $history;

    private InboundService $inbound;

    protected function setUp(): void
    {
        parent::setUp();
        $this->arrivals = new InMemoryArrivals();
        $this->history  = new InMemoryHistory();
        $clock          = new FixedClock(new DateTimeImmutable('2026-11-18 10:00:00'));
        $this->inbound  = new InboundService($this->arrivals, new History($this->history, $clock, new FixedUser(new Actor(7, 'Ana Test'))), $clock, new InboundRules(docks: 2, slotMinutes: 60, graceMinutes: 15, gateWaitMinutes: 30));
    }

    public function testADockOutsideTheDepotOrAlreadyTakenIsRefused(): void
    {
        $first  = $this->atGate('AVZ-1');
        $second = $this->atGate('AVZ-2');

        $this->refused('rampele 1–2', fn () => $this->inbound->dock($first, 3));
        $this->inbound->dock($first, 1);
        $this->refused('La rampa 1 se descarcă AVZ-1', fn () => $this->inbound->dock($second, 1));
        $this->assertSame(2, $this->inbound->dock($second, 2)->dock);

        $this->inbound->receive($first, ['SKU-1' => ['received' => 10, 'damaged' => 0]]);
        $this->inbound->depart($first);
        $third = $this->atGate('AVZ-3');
        $this->assertSame(1, $this->inbound->dock($third, 1)->dock, 'rampa se eliberează la recepție');

        $this->expectException(ArrivalNotFound::class);
        $this->inbound->depart(99);
    }

    public function testEveryStepIsInTheHistoryUnderTheArrivalNumber(): void
    {
        $id = $this->atGate('AVZ-7781');
        $this->inbound->dock($id, 2);
        $this->inbound->receive($id, ['SKU-1' => ['received' => 8, 'damaged' => 1]]);
        $this->inbound->depart($id);
        $this->inbound->resolve($id, 'Notă de credit în ERP');

        $entries = array_values(array_filter($this->history->all(), static fn (Entry $e) => $e->subject === 'AVZ-7781'));
        $this->assertSame([Action::ArrivalCheckedIn, Action::ArrivalDocked, Action::ArrivalReceived, Action::ArrivalDeparted, Action::ArrivalResolved], array_map(static fn (Entry $e) => $e->action, $entries));
        $this->assertSame(['Textil Prod SRL · B 214 MKD', 'Rampa 2 · B 214 MKD', '1 produs · Tricouri: lipsă 2 BUC, deteriorat 1 BUC', 'B 214 MKD', 'Notă de credit în ERP'], array_map(static fn (Entry $e) => $e->description(), $entries));
        $this->assertSame('Ana Test', $entries[0]->actor->name);
    }

    private function atGate(string $number): int
    {
        $arrival = $this->arrivals->save(Arrival::announce($number, 'Textil Prod SRL', null, new DateTimeImmutable('2026-11-18 10:00:00'), 60, 1, null, [new ArrivalLine('SKU-1', 'Tricouri', 'BUC', 10)], new DateTimeImmutable('2026-11-17 15:00:00')));

        return (int) $this->inbound->checkIn((int) $arrival->id, 'B 214 MKD')->id;
    }

    private function refused(string $message, Closure $step): void
    {
        try {
            $step();
            $this->fail("Trebuia refuzat: {$message}");
        } catch (InvalidArrivalStep $e) {
            $this->assertStringContainsString($message, $e->getMessage());
        }
    }
}
