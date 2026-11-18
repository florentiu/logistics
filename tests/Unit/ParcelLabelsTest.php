<?php

use Tests\TestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\TestData;
use Tms\Labels\LabelField;
use Tms\Planning\PlannedOrder;
use Tms\Settings\Settings;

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

        $labels->reset($order, 2);
        $this->assertSame([], $labels->editedKeys());
    }
}
