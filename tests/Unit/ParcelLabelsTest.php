<?php

use Tests\TestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\TestData;
use Tms\Labels\LabelField;
use Tms\Planning\PlannedOrder;
use Tms\Settings\Settings;
use Tms\Transport\Method;

/**
 * Foile pentru colete din nucleu, fără bază de date și fără framework:
 * aceleași foi ca prin baza de date (aceeași referință ca testul de caracterizare).
 *
 * @internal
 */
final class ParcelLabelsTest extends TestCase
{
    use Golden;
    use InMemoryTms;

    private const DAY = '2026-11-19';

    public function testSameTripLabelsAsThroughTheDatabase(): void
    {
        $service = $this->memService();
        $this->moveLikeFixture($service);
        $service->saveSettings(Settings::defaults()->withCompany(TestData::company()));

        $trip = $this->memLabels($service)->forTrip('v1', '2026-11-19');

        $this->assertGolden('foi-cursa-v1', ['vehicle' => $trip['trip']->vehicle->plate, 'labels' => self::withoutQr($trip['labels'])]);
    }

    public function testCorrectionsStayOnTheirLevel(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = current(array_filter($service->plan()->plan->orders, static fn (PlannedOrder $o) => $o->order->parcels >= 2))->order->number;

        $labels->save($order, 2, '2026-11-19', ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil']);
        $sheets = $labels->forOrder($order, '2026-11-19');

        $this->assertSame([$order, "{$order}-02"], $labels->editedKeys());
        $this->assertSame('Client Corectat', $sheets[0]->get(LabelField::RecipientName)); // nivel „comandă”: toate coletele
        $this->assertSame('', $sheets[0]->get(LabelField::Notes));                         // nivel „colet”: doar coletul 2
        $this->assertSame('Fragil', $sheets[1]->get(LabelField::Notes));

        $labels->reset($order, 2, '2026-11-19');
        $this->assertSame([], $labels->editedKeys());
    }

    public function testOrderOnATripGetsItsVanAndStop(): void
    {
        $service = $this->memService();
        $trip    = $service->plan()->plan->trip('v1');
        $stop    = $trip->stops[2];

        $block = $this->memLabels($service)->forOrder($stop->order->number, self::DAY)[0]->transport;

        $this->assertSame(['flota', 'Mașina proprie'], [$block->transport->key(), $block->label]);
        $this->assertSame([$trip->vehicle->plate, $trip->destination, 3, count($trip->stops)], [$block->plate, $block->destination, $block->stop, $block->stops]);
    }

    public function testOrderThatCameAfterTheCutoffSaysTomorrow(): void
    {
        $service = $this->memService();
        $late    = $service->plan()->tomorrow[0];

        $block = $this->memLabels($service)->forOrder($late->number, self::DAY)[0]->transport;

        $this->assertSame(['maine', 'Planul de mâine', null, null], [$block->transport->key(), $block->label, $block->plate, $block->stop]);
    }

    public function testUnknownOrderOrVanHasNoSheets(): void
    {
        $labels = $this->memLabels($this->memService());

        $this->assertNull($labels->forOrder('CMD-99999', self::DAY));
        $this->assertNull($labels->fields('CMD-99999', 1, self::DAY));
        $this->assertNull($labels->preview('CMD-99999', 1, self::DAY, ['notes' => 'x']));
        $this->assertNull($labels->forTrip('v9', self::DAY));
    }

    public function testTripSheetsFollowTheStops(): void
    {
        $service = $this->memService();
        $trip    = $service->plan()->plan->trip('v1');

        $sheets = $this->memLabels($service)->forTrip('v1', self::DAY)['labels'];

        $this->assertSame(
            array_map(static fn (PlannedOrder $s) => $s->order->number, $trip->stops),
            array_values(array_unique(array_map(static fn ($sheet) => $sheet->order, $sheets))),
        );
        $this->assertCount(array_sum(array_map(static fn (PlannedOrder $s) => $s->order->parcels, $trip->stops)), $sheets);
    }

    public function testPreviewShowsTheCorrectionButDoesNotSaveIt(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = $service->plan()->plan->orders[0]->order->number;

        $preview = $labels->preview($order, 1, self::DAY, ['notes' => 'Doar privit']);

        $this->assertSame(['Doar privit', ['notes']], [$preview->notes, $preview->edited]);
        $this->assertSame('', $labels->forOrder($order, self::DAY)[0]->notes);
        $this->assertSame([], $labels->editedKeys());
    }

    public function testWritingBackTheAutomaticValueRemovesTheCorrection(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = $service->plan()->plan->orders[0]->order;

        $labels->save($order->number, 1, self::DAY, ['notes' => 'Fragil', 'recipient.name' => $order->client]);
        $this->assertSame(["{$order->number}-01"], $labels->editedKeys()); // destinatarul era deja acela

        $labels->save($order->number, 1, self::DAY, ['notes' => '']);
        $this->assertSame([], $labels->editedKeys());
    }

    public function testFieldsShowWhatIsPrintedNextToWhatWasAutomatic(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = $service->plan()->plan->orders[0]->order;
        $labels->save($order->number, 1, self::DAY, ['recipient.name' => 'Client Corectat']);

        $fields = array_column($labels->fields($order->number, 1, self::DAY)['fields'], null, 'key');

        $this->assertSame(['comanda', 'Client Corectat', $order->client], [$fields['recipient.name']['level'], $fields['recipient.name']['value'], $fields['recipient.name']['auto']]);
        $this->assertSame(['colet', '', ''], [$fields['notes']['level'], $fields['notes']['value'], $fields['notes']['auto']]);
    }

    public function testParcelListHasTripsFirstThenCouriersThenUnplanned(): void
    {
        $service = $this->memService();
        $plan    = $service->plan()->plan;

        $groups = $this->memParcelList($service)->groups();

        $trips   = array_filter($plan->trips, static fn ($t) => ! $t->isEmpty());
        $methods = array_filter([Method::Platforma, Method::Curier, Method::Neplanificat], static fn (Method $m) => $plan->ordersWith($m));
        $this->assertSame(
            [...array_map(static fn ($t) => "vehicle:{$t->vehicle->id}", array_values($trips)), ...array_map(static fn (Method $m) => $m->value, array_values($methods))],
            array_column($groups, 'id'),
        );
        $this->assertSame(count($plan->orders), array_sum(array_map(static fn ($g) => count($g['orders']), $groups))); // fiecare comandă o dată
    }

    public function testParcelListMarksWhatWasCorrected(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = current(array_filter($service->plan()->plan->orders, static fn (PlannedOrder $o) => $o->order->parcels >= 3))->order->number;
        $edited  = function () use ($service, $order): array {
            foreach ($this->memParcelList($service)->groups() as $group) {
                foreach ($group['orders'] as $o) {
                    if ($o['id'] === $order) {
                        return array_column($o['parcels'], 'edited', 'n');
                    }
                }
            }

            return [];
        };

        $labels->save($order, 2, self::DAY, ['notes' => 'Fragil']);        // doar coletul 2
        $this->assertSame([1 => false, 2 => true, 3 => false], array_slice($edited(), 0, 3, true));

        $labels->save($order, 1, self::DAY, ['recipient.name' => 'Alt client']); // toată comanda
        $this->assertNotContains(false, $edited());
    }

}
