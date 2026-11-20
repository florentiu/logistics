<?php

use Tests\Support\InMemory\InMemoryTms;
use Tests\TestCase;
use Tms\History\Action;
use Tms\Planning\MoveTarget;
use Tms\Shipping\InvalidTransition;
use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentStatus as S;
use Tms\Transport\Method;

/**
 * Expedierile: se nasc din planul confirmat, primesc AWB-ul și trec prin stări numai
 * pe drumurile permise; fiecare pas rămâne în istoric.
 *
 * @internal
 */
final class ShippingTest extends TestCase
{
    use InMemoryTms;

    public function testStatusesMoveOnlyAlongAllowedPaths(): void
    {
        $this->assertSame([S::Booked, S::Cancelled], S::Ready->next());
        $this->assertTrue(S::Booked->canMoveTo(S::InTransit));  // transportatorul poate sări pași
        $this->assertTrue(S::Booked->canMoveTo(S::Ready));      // AWB anulat
        $this->assertFalse(S::InTransit->canMoveTo(S::Ready));  // după predare, AWB-ul nu se mai anulează
        $this->assertFalse(S::Ready->canMoveTo(S::Delivered));  // fără AWB nu pleacă nimic
        foreach ([S::Delivered, S::Returned, S::Cancelled] as $final) {
            $this->assertTrue($final->isFinal(), $final->value);
        }
        foreach (S::cases() as $status) {
            $this->assertNotContains($status, $status->next(), "{$status->value} nu trece în ea însăși");
        }
    }

    public function testAShipmentNeedsAnAwbBeforeItLeaves(): void
    {
        $at       = new DateTimeImmutable('2026-11-18 19:00:00');
        $shipment = Shipment::ready('CMD-1', '2026-11-18', 'curier', 2, $at);

        $this->assertRefused(static fn () => $shipment->moveTo(S::InTransit, $at), 'nu se poate trece');
        $this->assertRefused(static fn () => $shipment->moveTo(S::Booked, $at), 'odată cu AWB-ul');
        $this->assertRefused(static fn () => $shipment->book('a b', $at), '4–40');

        $booked = $shipment->book(' awb-123456 ', $at);
        $this->assertSame([S::Booked, 'AWB-123456'], [$booked->status, $booked->awb]);
        $this->assertRefused(static fn () => $booked->book('AWB-2', $at), 'doar când e „De expediat”');
        $this->assertRefused(static fn () => $booked->replan('platforma', 2, $at), 'nu se mai schimbă');
        $this->assertNull($booked->moveTo(S::Ready, $at)->awb); // AWB anulat: se poate pune altul
    }

    public function testConfirmingThePlanMakesOneShipmentPerCourierOrderAndFollowsLaterChanges(): void
    {
        $service = $this->memService();
        $open    = $service->plan()->plan->numbers(Method::Neplanificat);
        $service->move($open, MoveTarget::carrier('curier'));
        $day = $service->confirm();

        $couriers = array_values(array_filter($day->plan->orders, static fn ($o) => $o->is(Method::Curierat)));
        $made     = $this->memShipments->all();
        $this->assertSame(array_map(static fn ($o) => [$o->order->number, $o->carrier->id, $o->order->parcels], $couriers), array_map(static fn (Shipment $s) => [$s->orderNumber, $s->carrierId, $s->parcels], $made));
        $this->assertSame([S::Ready], array_values(array_unique(array_map(static fn (Shipment $s) => $s->status, $made), SORT_REGULAR)));
        $this->assertSame('Din planul confirmat', $this->memShipments->events($made[0]->id)[0]->note);

        // al doilea: alt transportator; al treilea: pe flotă; apoi confirmare din nou
        $service->move([$couriers[1]->order->number], MoveTarget::carrier($couriers[1]->carrier->id === 'curier' ? 'platforma' : 'curier'));
        $service->move([$couriers[2]->order->number], MoveTarget::method(Method::Flota));
        $service->confirm();

        $after = $this->memShipments->all();
        $this->assertCount(count($couriers), $after);                       // nicio expediere în plus
        $this->assertNotSame($couriers[1]->carrier->id, $after[1]->carrierId); // a urmat planul
        $this->assertSame(S::Cancelled, $after[2]->status);                 // a trecut pe flotă
        $this->assertSame('Nu mai pleacă prin curierat', $this->memShipments->events($after[2]->id)[1]->note);
    }

    public function testAwbAndStatusChangesAreKeptWithWhoAndWhen(): void
    {
        $service = $this->memService();
        $service->move($service->plan()->plan->numbers(Method::Neplanificat), MoveTarget::carrier('curier'));
        $service->confirm();
        $shipping = $this->memShipping(new Tms\Shared\FixedClock(new DateTimeImmutable('2026-11-19 09:30:00')));
        $carriers = $service->settings()->rules->carriers;
        $id       = $this->memShipments->all()[0]->id;

        $shipping->book($id, 'GLS123456');
        $shipping->changeStatus($id, S::InTransit);
        $shipping->changeStatus($id, S::Issue, 'Adresă greșită');
        $this->assertRefused(static fn () => $shipping->changeStatus($id, S::Ready), 'nu se poate trece');

        $this->assertSame(['ready', 'booked', 'in_transit', 'issue'], array_map(static fn ($e) => $e->status->value, $shipping->events($id)));
        $this->assertSame(1, $shipping->counts()['issue']);
        $this->assertSame(array_map(static fn (S $s) => $s->value, S::cases()), array_keys($shipping->counts())); // toate stările, și cele goale

        $log = array_slice($this->memHistory->all(), -3);
        $this->assertSame([Action::ShipmentBooked, Action::ShipmentStatus, Action::ShipmentStatus], array_map(static fn ($e) => $e->action, $log));
        $carrier = $carriers->get($this->memShipments->all()[0]->carrierId)->name;
        $this->assertSame(["{$carrier} · AWB GLS123456", 'AWB generat → În tranzit', 'În tranzit → Problemă · Adresă greșită'], array_map(static fn ($e) => $e->description(), $log));
        $this->assertSame(['Ana Test', '2026-11-19 09:30:00'], [$log[2]->actor->name, $log[2]->at->format('Y-m-d H:i:s')]);
    }

    private function assertRefused(Closure $action, string $message): void
    {
        try {
            $action();
            $this->fail("Trebuia să oprească: {$message}");
        } catch (InvalidTransition $e) {
            $this->assertStringContainsString($message, $e->getMessage());
        }
    }
}
