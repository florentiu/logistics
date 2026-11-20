<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\StockMove;
use Tms\Warehouse\WarehouseRepository;

/**
 * Încărcarea pe curse, prin HTTP, pe firma de test: planul confirmat al zilei are o
 * cursă a unei mașini (două opriri) și o comandă printr-un transportator. Pagina arată
 * încărcăturile cu ultima oprire întâi; o încărcătură pleacă doar când tot e cules, iar
 * atunci marfa iese din depozit. Fără modulul Încărcare, pagina nu există.
 *
 * @internal
 */
final class LoadingTest extends TenantFeatureTestCase
{
    /** @var array{vehicle: string, plate: string, first: string, second: string, carrier: string} */
    private array $plan;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
        $this->plan = $this->tenant->run(static function (): array {
            $warehouse = app(WarehouseRepository::class);
            foreach ([Location::receiving(), Location::dispatch(), Location::rack('A', 1, 1)] as $location) {
                $warehouse->saveLocation($location);
            }
            $at = new DateTimeImmutable('2026-11-17 10:00:00');
            $warehouse->record(new StockMove($at, MoveKind::Receipt, 'SKU-1', 'Tricouri din bumbac', 'BUC', 50, null, Location::RECEIVING, 'AVZ-1', 'Ana Test'));
            $warehouse->record(new StockMove($at, MoveKind::Putaway, 'SKU-1', 'Tricouri din bumbac', 'BUC', 50, Location::RECEIVING, 'A-01-1', 'AVZ-1', 'Ana Test'));

            // trei comenzi fixe ale zilei, cu produse din ERP, în planul confirmat la 16:30
            [$first, $second, $carrier] = DB::table('orders')->where('received_at', '>=', '2026-11-18 00:00:00')->orderBy('received_at')->limit(3)->pluck('number')->all();
            foreach ([$first, $second, $carrier] as $number) {
                DB::table('orders')->where('number', $number)->update(['lines' => json_encode([['sku' => 'SKU-1', 'name' => 'Tricouri din bumbac', 'qty' => 2]])]);
            }
            $vehicle = DB::table('vehicles')->orderBy('sort')->first(['id', 'plate']);
            DB::table('plans')->insert(['plan_date' => '2026-11-18', 'confirmed_at' => '2026-11-18 16:30:00']);
            DB::table('plan_items')->insert([
                ['plan_date' => '2026-11-18', 'order_number' => $first, 'method' => 'flota', 'vehicle_id' => $vehicle->id, 'stop' => 1, 'reason' => ''],
                ['plan_date' => '2026-11-18', 'order_number' => $second, 'method' => 'flota', 'vehicle_id' => $vehicle->id, 'stop' => 2, 'reason' => ''],
                ['plan_date' => '2026-11-18', 'order_number' => $carrier, 'method' => 'platforma', 'vehicle_id' => null, 'stop' => null, 'reason' => ''],
            ]);

            return ['vehicle' => (string) $vehicle->id, 'plate' => (string) $vehicle->plate, 'first' => (string) $first, 'second' => (string) $second, 'carrier' => (string) $carrier];
        });
        $this->api('POST', 'api/picks/prepare')->assertOk();
    }

    public function testATripLeavesWhenAllItsOrdersArePicked(): void
    {
        ['vehicle' => $vehicle, 'plate' => $plate, 'first' => $first, 'second' => $second] = $this->plan;
        $trip = "flota:{$vehicle}";

        $page = $this->get($this->url('warehouse/loading'))->assertOk()->getContent(); // implicit: ultimul plan confirmat
        $this->assertStringContainsString('confirmat la 18.11 16:30', $page);
        $this->assertStringContainsString("<h2>{$plate}</h2>", $page);
        $this->assertStringContainsString('Platformă curierat', $page);
        $this->assertLessThan(strpos($page, ">{$first}<"), strpos($page, ">{$second}<"), 'ultima oprire intră prima');

        $this->api('POST', 'api/loads/load', ['date' => '2026-11-18', 'load' => $trip])->assertStatus(422)
            ->assertJsonPath('error', "{$plate}: 2 comenzi nu sunt culese ({$second}, {$first}). Culege-le întâi.");

        foreach ([$first, $second] as $number) {
            $id = $this->tenant->run(static fn () => DB::table('picks')->where('order_number', $number)->value('id'));
            $this->api('POST', "api/picks/{$id}/pick")->assertOk();
        }
        $this->assertStringContainsString('Gata de încărcare', $this->get($this->url('warehouse/loading?date=2026-11-18'))->getContent());

        $this->api('POST', 'api/loads/load', ['date' => '2026-11-18', 'load' => $trip])->assertOk()
            ->assertJson(['load' => ['key' => $trip, 'title' => $plate, 'status' => 'loaded', 'orders' => 2]]);
        $this->api('POST', 'api/loads/load', ['date' => '2026-11-18', 'load' => $trip])->assertStatus(422);

        $this->tenant->run(function () use ($first, $second, $plate) {
            $this->assertSame(['loaded', 'loaded'], DB::table('picks')->whereIn('order_number', [$first, $second])->pluck('status')->all());
            $this->assertSame(0, (int) DB::table('stock')->where('location', Location::DISPATCH)->count(), 'marfa a ieșit din depozit');
            $this->assertTrue(DB::table('loads')->where('plan_date', '2026-11-18')->where('title', $plate)->where('user_name', 'Ana Test')->exists());
            $this->assertTrue(DB::table('history')->where('action', 'load.done')->where('subject', $plate)->exists());
        });
        $this->assertStringContainsString('1 din 2 încărcate', $this->get($this->url('warehouse/loading'))->getContent());
    }

    public function testWhatCannotBeLoaded(): void
    {
        $this->api('POST', 'api/loads/load', ['date' => '2026-11-18', 'load' => 'platforma'])->assertStatus(422)
            ->assertJsonPath('error', "Platformă curierat: comanda {$this->plan['carrier']} nu e culeasă. Culege-o întâi.");
        $this->api('POST', 'api/loads/load', ['date' => 'ieri', 'load' => 'platforma'])->assertStatus(422);
        $this->api('POST', 'api/loads/load', ['date' => '2026-11-17', 'load' => 'platforma'])->assertStatus(422)
            ->assertJsonPath('error', 'Nu există încărcătura aceasta în planul confirmat din 17.11.2026.');
        $this->assertStringContainsString('Planul din 17.11.2026 nu e confirmat', $this->get($this->url('warehouse/loading?date=2026-11-17'))->assertOk()->getContent());
    }

    public function testWithoutTheLoadingModuleThereIsNoLoadingPage(): void
    {
        $this->artisan('tms:module', ['firma' => 'test', '--opreste' => ['loading']])->assertSuccessful();
        tenancy()->end();

        $this->get($this->url('warehouse/loading'))->assertNotFound();
        $this->api('POST', 'api/loads/load', ['date' => '2026-11-18', 'load' => 'platforma'])->assertNotFound();
        $this->get($this->url('warehouse/picking'))->assertOk(); // depozitul merge mai departe, cu încărcarea pe comandă
    }
}
