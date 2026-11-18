<?php

use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use Config\Services;
use Tests\Support\Golden;
use Tests\Support\TmsFixture;
use Tms\Demo\DemoData;
use Tms\Geo\Locations;
use Tms\Planning\Depot;
use Tms\Planning\Settings;

/**
 * Comportamentul planificării, fotografiat înainte de refactorizare
 * (fișierele din tests/_support/golden/). Datele și ora sunt fixe.
 *
 * @internal
 */
final class PlanningCharacterizationTest extends CIUnitTestCase
{
    use DatabaseTestTrait;
    use Golden;
    use TmsFixture;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loadFixture();
    }

    public function testDemoOrdersAreStable(): void
    {
        $orders = DemoData::orders(7, self::now());

        $this->assertGolden('demo-orders', [
            'count'  => count($orders),
            'sha1'   => sha1(json_encode($orders)),
            'first'  => $orders[0],
            'fleet'  => DemoData::FLEET,
            'cities' => Locations::cityNames(),
            'depot'  => Depot::locate('nu există'),
        ]);
    }

    public function testPlanWithMoves(): void
    {
        $moves = $this->loadMoves();
        $plan  = (Services::planService($this->db))->plan(self::now());

        $this->assertSame(count($moves), $plan['movesCount']);
        $this->assertGolden('plan-cu-mutari', $plan);
    }

    public function testPlanWithoutMoves(): void
    {
        $this->loadMoves();
        $planning = Services::planService($this->db);
        $planning->clearMoves();

        $this->assertGolden('plan-fara-mutari', $planning->plan(self::now()));
    }

    public function testMoveTargets(): void
    {
        $planning = Services::planService($this->db);
        $targets  = [null, '', 'flota', 'platforma', 'curier', 'neplanificat', 'maine', 'vehicle:v1', 'vehicle:v9', 'xyz', 123];

        $this->assertGolden('tinte-mutari', array_map(static fn ($t) => [$t, $planning->isTarget($t)], $targets));

        $numbers = $this->windowNumbers();
        $planning->move([$numbers[1], $numbers[2]], 'curier');
        $planning->move([$numbers[2]], null);
        $this->assertSame([$numbers[1] => 'curier'], $planning->moves());
    }

    public function testConfirmedPastDayAndLookups(): void
    {
        $planning = Services::planService($this->db);
        $planning->confirmPastDay(new DateTimeImmutable('2026-11-17'));

        $items = $this->db->table('plan_items')->orderBy('order_number')->get()->getResultArray();
        $plans = $this->db->table('plans')->get()->getResultArray();

        $plan    = $planning->plan(self::now());
        $sample  = [$items[0]['order_number'], $items[3]['order_number'], $plan['orders'][0]['id'], $plan['tomorrow'][0]['id'] ?? 'lipsă', 'CMD-99999'];
        $methods = [];
        foreach (['flota', 'platforma', 'curier', 'neplanificat', 'maine'] as $method) {
            $methods[$method] = $planning->numbersWithMethod($method);
        }

        $this->assertGolden('zi-confirmata', [
            'plans'       => $plans,
            'items'       => $items,
            'byMethod'    => $methods,
            'transportFor' => $planning->transportFor($sample),
        ]);
    }

    public function testSettings(): void
    {
        $planning = Services::planService($this->db);
        $this->assertSame(Settings::DEFAULTS, $planning->settings());

        $valid                    = Settings::DEFAULTS;
        $valid['company']['name'] = 'Firma Test SRL';
        $valid['company']['cui']  = 'RO12345678';
        $valid['depot']           = 'Brașov';
        $valid['maxDetourKm']     = '20';
        [$clean, $errors]         = $planning->validateSettings($valid);
        $this->assertSame([], $errors);

        $invalid = [
            'cutoff'      => '25:00',
            'planningEnd' => '10:00',
            'depot'       => 'Atlantida',
            'bigParcels'  => -1,
            'rates'       => ['platforma' => ['perParcel' => 'x']],
            'company'     => ['name' => '', 'cui' => '12a'],
            'smallByZone' => ['banat' => 'flota'],
        ];

        $planning->saveSettings($clean);
        $saved = $planning->settings();

        $planning->setLogo('logo-firma.png');
        $withLogo = $planning->settings()['company'];
        $this->assertSame('logo-firma.png', $withLogo['logoFile']);
        $this->assertGreaterThan(0, $withLogo['logoVersion']);

        $planning->resetSettings();

        $this->assertGolden('setari', [
            'clean'   => $clean,
            'invalid' => $planning->validateSettings($invalid),
            'saved'   => $saved,
            'reset'   => $planning->settings(),
        ]);
    }
}
