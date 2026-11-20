<?php

use Tests\Support\FixedUser;
use Tests\Support\InMemory\InMemoryHistory;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\MovableClock;
use Tests\TestCase;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\History;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlannedOrder;
use Tms\Shared\Actor;
use Tms\Transport\Method;

/**
 * Istoricul acțiunilor, în memorie: cine a mutat, a confirmat și a corectat,
 * când, și ce s-a schimbat (scris în momentul acțiunii).
 *
 * @internal
 */
final class HistoryTest extends TestCase
{
    use InMemoryTms;

    private const DAY = '2026-11-19';

    public function testEveryMoveKeepsWhoWhenAndFromWhereToWhere(): void
    {
        $service = $this->memService();
        $order   = $service->plan()->plan->orders[0]->order->number;
        $plate   = $service->fleet()[1]->plate; // v2

        $service->move([$order], MoveTarget::vehicle('v2'));
        $service->move([$order], MoveTarget::vehicle('v2')); // e deja acolo: nimic nou
        $service->move([$order], MoveTarget::carrier('curier'));
        $service->move([$order], MoveTarget::method(Method::Flota));
        $service->move([$order], null);

        $entries = $this->memHistory->all();
        $this->assertSame([
            "Propunerea automată → Mașina {$plate}",
            "Mașina {$plate} → Curier",
            'Curier → Flota proprie',
            'Flota proprie → Propunerea automată',
        ], array_map(static fn (Entry $e) => $e->description(), $entries));

        $first = $entries[0];
        $this->assertSame([Action::PlanMove, $order, self::NOW, 7, 'Ana Test'], [$first->action, $first->subject, $first->at->format('Y-m-d H:i:s'), $first->actor->id, $first->actor->name]);
        $this->assertSame([null, 'vehicle:v2'], [$first->details['from'], $first->details['to']]);
    }

    public function testConfirmingAndClearingAreKeptForTheDay(): void
    {
        $service = $this->memService();
        $open    = $service->plan()->plan->numbers(Method::Neplanificat);

        $service->clearMoves(); // nu era nicio mutare: nimic de ținut minte
        try {
            $service->confirm();
        } catch (DomainException) {
            // confirmarea refuzată nu rămâne în istoric
        }
        $this->assertSame([], $this->memHistory->all());

        $service->move($open, MoveTarget::carrier('curier'));
        $day = $service->confirm();
        $service->clearMoves();

        [$confirmed, $shipments, $cleared] = array_slice($this->memHistory->all(), count($open));
        $trips    = count(array_filter($day->plan->trips, static fn ($t) => ! $t->isEmpty()));
        $couriers = count(array_filter($day->plan->orders, static fn ($o) => $o->is(Method::Curierat)));

        $this->assertSame([Action::PlanConfirmed, '2026-11-18'], [$confirmed->action, $confirmed->subject]);
        $this->assertSame(['orders' => count($day->plan->orders), 'trips' => $trips], $confirmed->details);
        $this->assertSame(count($day->plan->orders) . " comenzi, {$trips} curse", $confirmed->description());

        // la confirmare, modulul Expedieri (observator) face câte o expediere pe comandă trimisă prin curierat
        $this->assertSame([Action::ShipmentsCreated, '2026-11-18', ['count' => $couriers]], [$shipments->action, $shipments->subject, $shipments->details]);
        $this->assertSame([Action::PlanMovesCleared, ['count' => count($open)]], [$cleared->action, $cleared->details]);
    }

    public function testCorrectionsKeepEachChangedFieldBeforeAndAfter(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = current(array_filter($service->plan()->plan->orders, static fn (PlannedOrder $o) => $o->order->parcels >= 2))->order;

        $labels->save($order->number, 2, self::DAY, ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil']);
        $labels->save($order->number, 2, self::DAY, ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil']); // la fel: nimic nou
        $labels->reset($order->number, 2, self::DAY);
        $labels->reset($order->number, 2, self::DAY); // nu mai e nimic de șters

        [$corrected, $reset] = $this->memHistory->all();

        $this->assertSame([Action::LabelCorrected, "{$order->number}-02"], [$corrected->action, $corrected->subject]);
        $this->assertSame([
            ['field' => 'recipient.name', 'label' => 'Destinatar', 'level' => 'comanda', 'from' => $order->client, 'to' => 'Client Corectat'],
            ['field' => 'notes', 'label' => 'Observații', 'level' => 'colet', 'from' => '', 'to' => 'Fragil'],
        ], $corrected->details['fields']);
        $this->assertSame("Destinatar: {$order->client} → Client Corectat (toată comanda); Observații: — → Fragil", $corrected->description());

        $this->assertSame(Action::LabelReset, $reset->action);
        $this->assertSame("Destinatar: Client Corectat → {$order->client} (toată comanda); Observații: Fragil → —", $reset->description());
        $this->assertCount(2, $this->memHistory->all());
    }

    public function testADayShowsItsOwnActionsNewestFirstAndCanBeSearched(): void
    {
        $clock   = new MovableClock(new DateTimeImmutable('2026-11-18 23:59:59'));
        $history = new History($entries = new InMemoryHistory(), $clock, new FixedUser(Actor::system()));

        $history->record(Action::PlanMove, 'CMD-30001', ['from_label' => 'Curier', 'to_label' => 'Propunerea automată']);
        $clock->moveTo('2026-11-19 00:00:00');
        $history->record(Action::LabelCorrected, 'CMD-30002-01');
        $clock->moveTo('2026-11-19 08:15:00');
        $history->record(Action::PlanConfirmed, '2026-11-19', ['orders' => 1, 'trips' => 1]);

        $subjects = static fn (array $found) => array_map(static fn (Entry $e) => $e->subject, $found);
        $this->assertSame(['CMD-30001'], $subjects($history->ofDay(new DateTimeImmutable('2026-11-18 12:00'))));
        $this->assertSame(['2026-11-19', 'CMD-30002-01'], $subjects($history->ofDay(new DateTimeImmutable('2026-11-19'))));
        $this->assertSame(['CMD-30002-01'], $subjects($history->ofDay(new DateTimeImmutable('2026-11-19'), 'cmd-30002')));

        $confirmed = $entries->all()[2];
        $this->assertSame(['Sistem', null, '1 comandă, 1 cursă'], [$confirmed->actor->name, $confirmed->actor->id, $confirmed->description()]);
    }
}
