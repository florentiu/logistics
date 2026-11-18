<?php

use CodeIgniter\Test\CIUnitTestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;
use Tms\Planning\Settings;

/**
 * Foile pentru colete din nucleu, fără bază de date și fără framework:
 * aceleași foi ca prin baza de date (aceeași referință ca testul de caracterizare).
 *
 * @internal
 */
final class ParcelLabelsTest extends CIUnitTestCase
{
    use Golden;
    use InMemoryTms;

    public function testSameTripLabelsAsThroughTheDatabase(): void
    {
        $service = $this->memService();
        $this->moveLikeFixture($service);
        $settings            = Settings::DEFAULTS;
        $settings['company'] = ['name' => 'Firma Test SRL', 'cui' => '12345678', 'street' => 'Str. Depozitului', 'number' => '7', 'postalCode' => '010101', 'logoFile' => '', 'logoVersion' => 0];
        $service->saveSettings($settings);

        $trip = $this->memLabels($service)->forTrip('v1', '2026-11-19');

        $this->assertGolden('foi-cursa-v1', ['vehicle' => $trip['vehicle']['plate'], 'labels' => self::withoutQr($trip['labels'])]);
    }

    public function testCorrectionsStayOnTheirLevel(): void
    {
        $service = $this->memService();
        $labels  = $this->memLabels($service);
        $order   = current(array_filter($service->plan()['orders'], static fn ($o) => $o['parcels'] >= 2))['id'];

        $labels->save($order, 2, '2026-11-19', ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil']);
        $sheets = $labels->forOrder($order, '2026-11-19');

        $this->assertSame([$order, "{$order}-02"], $labels->editedKeys());
        $this->assertSame('Client Corectat', $sheets[0]['recipient']['name']); // nivel „comandă”: toate coletele
        $this->assertSame('', $sheets[0]['notes']);                            // nivel „colet”: doar coletul 2
        $this->assertSame('Fragil', $sheets[1]['notes']);

        $labels->reset($order, 2);
        $this->assertSame([], $labels->editedKeys());
    }
}
