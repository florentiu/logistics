<?php

use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use Config\Services;
use Tests\Support\Golden;
use Tests\Support\TmsFixture;
use Tms\ETransport\ETransport;
use Tms\Labels\ParcelLabels;
use Tms\Planning\Depot;
use Tms\Planning\PlanService;
use Tms\Planning\Settings;

/**
 * Foile pentru colete și declarațiile e-Transport, fotografiate înainte de refactorizare.
 *
 * @internal
 */
final class LabelsAndETransportCharacterizationTest extends CIUnitTestCase
{
    use DatabaseTestTrait;
    use Golden;
    use TmsFixture;

    private const DATE = '2026-11-19';

    private PlanService $planning;
    private array $plan;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loadFixture();
        $this->loadMoves();

        $this->planning = Services::planService($this->db);
        $settings       = Settings::DEFAULTS;
        $settings['company'] = ['name' => 'Firma Test SRL', 'cui' => '12345678', 'street' => 'Str. Depozitului', 'number' => '7', 'postalCode' => '010101', 'logoFile' => '', 'logoVersion' => 0];
        $this->planning->saveSettings($settings);
        $this->plan = $this->planning->plan(self::now()); // planul zilei fixe rămâne în cache
    }

    private function firstWith(string $method): array
    {
        return current(array_filter($this->plan['orders'], static fn ($o) => $o['method'] === $method));
    }

    public function testLabelsForOrders(): void
    {
        $labels = Services::parcelLabels($this->planning, $this->db);
        $result = [];
        foreach (['flota', 'platforma', 'curier'] as $method) {
            $result[$method] = self::withoutQr($labels->forOrder($this->firstWith($method)['id'], self::DATE));
        }
        $result['tomorrow'] = self::withoutQr($labels->forOrder($this->plan['tomorrow'][0]['id'], self::DATE));
        $result['missing']  = $labels->forOrder('CMD-99999', self::DATE);

        $this->assertGolden('foi-comenzi', $result);
    }

    public function testLabelsForTrip(): void
    {
        $trip = (Services::parcelLabels($this->planning, $this->db))->forTrip('v1', self::DATE);

        $this->assertNull((Services::parcelLabels($this->planning, $this->db))->forTrip('v9', self::DATE));
        $this->assertGolden('foi-cursa-v1', ['vehicle' => $trip['vehicle']['plate'], 'labels' => self::withoutQr($trip['labels'])]);
    }

    public function testManualCorrections(): void
    {
        $labels = Services::parcelLabels($this->planning, $this->db);
        $order  = $this->firstWith('flota')['id'];

        [$values, $errors] = ParcelLabels::clean(['recipient.name' => '  Client Corectat  ', 'notes' => 'Fragil', 'content.kg' => '9,5', 'date' => 'mâine', 'transport.stop' => '2a', 'necunoscut' => 'x']);
        $labels->save($order, 1, self::DATE, ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil', 'content.kg' => '9.5']);
        $edited = self::withoutQr($labels->forOrder($order, self::DATE));
        $keys   = $labels->editedKeys();
        $labels->reset($order, 1);

        $this->assertGolden('corecturi-foi', [
            'clean'      => [$values, $errors],
            'edited'     => $edited,
            'editedKeys' => $keys,
            'afterReset' => $labels->editedKeys(),
            'fields'     => ParcelLabels::FIELDS,
        ]);
    }

    public function testETransportForTrip(): void
    {
        $vehicle    = current(array_filter($this->plan['vehicles'], static fn ($v) => $v['id'] === 'v1'));
        $eTransport = new ETransport($this->plan['settings']['company'], Depot::locate($this->plan['settings']['depot']));

        $declarations = [];
        foreach ($vehicle['orders'] as $order) {
            $xml            = $eTransport->xml($order, $vehicle, self::DATE);
            $declarations[] = $eTransport->summary($order) + [
                'errors' => ETransport::validate($xml),
                'file'   => ETransport::fileName($order, $vehicle, self::DATE),
                'xml'    => $xml,
            ];
        }
        $empty = new ETransport(['name' => '', 'cui' => '', 'street' => ''], Depot::locate('București'));

        $this->assertGolden('etransport-v1', [
            'missingCompany' => $eTransport->missingCompanyData(),
            'missingEmpty'   => $empty->missingCompanyData(),
            'invalidXml'     => ETransport::validate($empty->xml($vehicle['orders'][0], $vehicle, self::DATE)),
            'plate'          => ETransport::plate('B 01 TMS'),
            'declarations'   => $declarations,
        ]);
    }
}
