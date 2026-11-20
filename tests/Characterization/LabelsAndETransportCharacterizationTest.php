<?php

use Tests\Support\Golden;
use Tests\Support\TestData;
use Tests\Support\TmsFixture;
use Tests\TenantTestCase;
use Tms\ETransport\ETransport;
use Tms\Labels\CorrectionForm;
use Tms\Labels\LabelField;
use Tms\Labels\ParcelLabels;
use Tms\Planning\DayPlan;
use Tms\Planning\PlanService;
use Tms\Settings\Company;
use Tms\Settings\Depot;
use Tms\Settings\Settings;
use Tms\Transport\Method;

/**
 * Foile pentru colete și declarațiile e-Transport, fotografiate înainte de refactorizare.
 *
 * @internal
 */
final class LabelsAndETransportCharacterizationTest extends TenantTestCase
{
    use Golden;
    use TmsFixture;

    private const DATE = '2026-11-19';

    private PlanService $planning;
    private DayPlan $day;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loadFixture();
        $this->loadMoves();

        $this->planning = app(PlanService::class);
        $this->planning->saveSettings(Settings::defaults()->withCompany(TestData::company()));
        $this->day = $this->planning->plan();
    }

    /** Prima comandă din coloana dată („flota”, „platforma” …). */
    private function firstWith(string $lane): string
    {
        return $this->day->plan->numbersIn($lane)[0];
    }

    public function testLabelsForOrders(): void
    {
        $labels = app(ParcelLabels::class, ['planning' => $this->planning]);
        $result = [];
        foreach (['flota', 'platforma', 'curier'] as $lane) {
            $result[$lane] = self::withoutQr($labels->forOrder($this->firstWith($lane), self::DATE));
        }
        $result['tomorrow'] = self::withoutQr($labels->forOrder($this->day->tomorrow[0]->number, self::DATE));
        $result['missing']  = $labels->forOrder('CMD-99999', self::DATE);

        $this->assertGolden('foi-comenzi', $result);
    }

    public function testLabelsForTrip(): void
    {
        $sheets = app(ParcelLabels::class, ['planning' => $this->planning])->forTrip('v1', self::DATE);

        $this->assertNull(app(ParcelLabels::class, ['planning' => $this->planning])->forTrip('v9', self::DATE));
        $this->assertGolden('foi-cursa-v1', ['vehicle' => $sheets['trip']->vehicle->plate, 'labels' => self::withoutQr($sheets['labels'])]);
    }

    public function testManualCorrections(): void
    {
        $labels = app(ParcelLabels::class, ['planning' => $this->planning]);
        $order  = $this->firstWith('flota');

        $form = CorrectionForm::submit(['recipient.name' => '  Client Corectat  ', 'notes' => 'Fragil', 'content.kg' => '9,5', 'date' => 'mâine', 'transport.stop' => '2a', 'necunoscut' => 'x']);
        $labels->save($order, 1, self::DATE, ['recipient.name' => 'Client Corectat', 'notes' => 'Fragil', 'content.kg' => '9.5']);
        $edited = self::withoutQr($labels->forOrder($order, self::DATE));
        $keys   = $labels->editedKeys();
        $labels->reset($order, 1, self::DATE);

        $this->assertGolden('corecturi-foi', [
            'clean'      => [$form->values, $form->errors],
            'edited'     => $edited,
            'editedKeys' => $keys,
            'afterReset' => $labels->editedKeys(),
            'fields'     => array_merge(...array_map(static fn (LabelField $f) => [$f->value => [$f->level()->value, $f->label()]], LabelField::cases())),
        ]);
    }

    public function testETransportForTrip(): void
    {
        $trip       = $this->day->plan->trip('v1');
        $eTransport = new ETransport($this->day->settings->company, $this->day->settings->depot);

        $declarations = [];
        foreach ($trip->stops as $stop) {
            $xml            = $eTransport->xml($stop->order, $trip->vehicle, self::DATE);
            $declarations[] = $eTransport->summary($stop->order, $stop->stop) + [
                'errors' => ETransport::validate($xml),
                'file'   => ETransport::fileName($stop->order, $stop->stop, $trip->vehicle, self::DATE),
                'xml'    => $xml,
            ];
        }
        $empty = new ETransport(new Company(), Depot::locate('București'));

        $this->assertGolden('etransport-v1', [
            'missingCompany' => $eTransport->missingCompanyData(),
            'missingEmpty'   => $empty->missingCompanyData(),
            'invalidXml'     => ETransport::validate($empty->xml($trip->stops[0]->order, $trip->vehicle, self::DATE)),
            'plate'          => ETransport::plate('B 01 TMS'),
            'declarations'   => $declarations,
        ]);
    }
}
