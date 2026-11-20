<?php

use App\Infrastructure\Rows;
use Illuminate\Support\Facades\DB;
use Tests\Support\Golden;
use Tests\Support\TmsFixture;
use Tests\TenantTestCase;
use Tms\Geo\Locations;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlanService;
use Tms\Planning\TransportLookup;
use Tms\Settings\Depot;
use Tms\Settings\Settings;
use Tms\Settings\SettingsForm;
use Tms\Settings\SettingsStore;
use Tms\Shared\FixedClock;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Comportamentul planificării, fotografiat înainte de refactorizare
 * (fișierele din tests/Support/golden/). Datele și ora sunt fixe.
 *
 * @internal
 */
final class PlanningCharacterizationTest extends TenantTestCase
{
    use Golden;
    use TmsFixture;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loadFixture();
    }

    public function testLocations(): void
    {
        $this->assertGolden('localitati', [
            'cities' => Locations::cityNames(),
            'depot'  => Depot::locate('nu există')->toArray(),
        ]);
    }

    public function testPlanWithMoves(): void
    {
        $moves = $this->loadMoves();
        $plan  = app(PlanService::class)->plan();

        $this->assertSame(count($moves), $plan->movesCount);
        $this->assertGolden('plan-cu-mutari', $plan);
    }

    public function testPlanWithoutMoves(): void
    {
        $this->loadMoves();
        $planning = app(PlanService::class);
        $planning->clearMoves();

        $this->assertGolden('plan-fara-mutari', $planning->plan());
    }

    public function testMoveTargets(): void
    {
        $planning = app(PlanService::class);
        $targets  = [null, '', 'flota', 'platforma', 'curier', 'neplanificat', 'maine', 'vehicle:v1', 'vehicle:v9', 'xyz', 123];

        $this->assertGolden('tinte-mutari', array_map(static fn ($t) => [$t, $planning->isTarget($t)], $targets));

        $numbers = $this->windowNumbers();
        $planning->move([$numbers[1], $numbers[2]], MoveTarget::carrier('curier'));
        $planning->move([$numbers[2]], null);
        $this->assertSame([$numbers[1] => 'curier'], array_map('strval', $planning->moves()));
    }

    public function testConfirmedPastDayAndLookups(): void
    {
        // ieri la 18:40 dispecerul a trimis prin platformă ce nu a încăput și a confirmat
        $yesterday = app()->make(PlanService::class, ['clock' => new FixedClock(new DateTimeImmutable('2026-11-17 18:40:00'))]);
        $open      = $yesterday->plan()->plan->numbers(Method::Neplanificat);
        $yesterday->move($open, MoveTarget::carrier('platforma'));
        $yesterday->confirm();

        $planning = app(PlanService::class);

        $items = Rows::all(DB::table('plan_items')->orderBy('order_number')->get());
        $plans = Rows::all(DB::table('plans')->get());

        $day     = $planning->plan();
        $lookup  = app(TransportLookup::class);
        $sample  = [$items[0]['order_number'], $items[3]['order_number'], $day->plan->orders[0]->order->number, $day->tomorrow[0]->number ?? 'lipsă', 'CMD-99999'];
        $methods = [];
        foreach (['flota', 'platforma', 'curier', 'neplanificat', 'maine'] as $method) {
            $methods[$method] = $lookup->numbersWith($day, $method);
        }

        $this->assertGolden('zi-confirmata', [
            'plans'       => $plans,
            'items'       => $items,
            'byMethod'    => $methods,
            'transportFor' => array_map(static fn (OrderTransport $t) => $t->toArray(), $lookup->find($day, $sample)),
        ]);
    }

    public function testSettings(): void
    {
        $planning = app(PlanService::class);
        $this->assertSame(Settings::DEFAULTS, $planning->settings()->toArray());

        $valid                    = Settings::DEFAULTS;
        $valid['company']['name'] = 'Firma Test SRL';
        $valid['company']['cui']  = 'RO12345678';
        $valid['depot']           = 'Brașov';
        $valid['maxDetourKm']     = '20';
        $form                     = SettingsForm::submit($valid, $planning->settings());
        $this->assertSame([], $form->errors());
        $clean = $form->settings();

        $invalid = [
            'cutoff'      => '25:00',
            'planningEnd' => '10:00',
            'depot'       => 'Atlantida',
            'bigParcels'  => -1,
            'carriers'    => [['id' => 'platforma', 'name' => '', 'perParcel' => 'x', 'integration' => 'api-necunoscut']],
            'company'     => ['name' => '', 'cui' => '12a'],
            'smallByZone' => ['banat' => 'flota'],
        ];

        $planning->saveSettings($clean);
        $saved = $planning->settings();

        app(SettingsStore::class)->setLogo('logo-firma.png');
        $withLogo = $planning->settings()->company;
        $this->assertSame('logo-firma.png', $withLogo->logoFile);
        $this->assertGreaterThan(0, $withLogo->logoVersion);
        $this->assertSame('Brașov', $planning->settings()->depot->name); // logo-ul nu atinge restul setărilor

        $planning->resetSettings();
        $rejected = SettingsForm::submit($invalid, $planning->settings());

        $this->assertGolden('setari', [
            'clean'   => $clean->toArray(),
            'invalid' => [$rejected->settings()->toArray(), $rejected->errors()],
            'saved'   => $saved->toArray(),
            'reset'   => $planning->settings()->toArray(),
        ]);
    }
}
