<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalRepository;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;
use Tms\Warehouse\Location;
use Tms\Warehouse\WarehouseRepository;

/**
 * Depozitul, prin HTTP, pe firma de test: marfa recepționată la Sosiri intră în zona
 * de recepție, se depozitează pe un raft (cel sugerat), iar mișcările rămân în
 * registru; locațiile blocate nu primesc marfă; marfa uitată în recepție apare la
 * „De rezolvat”. Fără modulul Depozit, recepția nu face stoc.
 *
 * @internal
 */
final class WarehouseTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
        $this->tenant->run(static function () {
            $warehouse = app(WarehouseRepository::class);
            foreach ([['A', 1, 1], ['A', 1, 2], ['B', 4, 2]] as [$row, $column, $level]) {
                $warehouse->saveLocation(Location::rack($row, $column, $level));
            }
            $warehouse->saveLocation(Location::receiving());
        });
    }

    public function testReceivedGoodsArePutAwayOnTheSuggestedRack(): void
    {
        $this->receive('AVZ-7781', ['SKU-1' => [96, 2], 'SKU-2' => [30, 0]]);

        $stock = $this->get($this->url('warehouse'))->assertOk()->getContent();
        $this->assertStringContainsString('SKU-1', $stock);
        $putaway = $this->get($this->url('warehouse/putaway'))->assertOk()->getContent();
        $this->assertStringContainsString('data-product="SKU-1" data-name="Tricouri din bumbac" data-quantity="94" data-unit="BUC" data-suggested="A-01-1"', $putaway);

        $this->api('POST', 'api/stock/putaway', ['product' => 'SKU-1', 'quantity' => 'tot', 'location' => 'A-01-1'])->assertStatus(422);
        $this->api('POST', 'api/stock/putaway', ['product' => 'SKU-1', 'quantity' => 95, 'location' => 'A-01-1'])->assertStatus(422);
        $this->api('POST', 'api/stock/putaway', ['product' => 'SKU-1', 'quantity' => 94, 'location' => ' a-01-1 '])->assertOk()->assertJson(['move' => ['to' => 'A-01-1', 'quantity' => 94]]);

        $this->assertStringContainsString('A-01-1</span> 94', $this->get($this->url('warehouse'))->getContent());
        $moves = $this->get($this->url('warehouse/moves?date=2026-11-18'))->assertOk()->getContent();
        $this->assertStringContainsString('Intrare din recepție', $moves);
        $this->assertStringContainsString('Depozitare', $moves);
        $this->assertTrue($this->tenant->run(static fn () => DB::table('history')->where('action', 'stock.putaway')->where('subject', 'SKU-1')->where('user_name', 'Ana Test')->exists()));
    }

    public function testABlockedLocationTakesNothingUntilUnblocked(): void
    {
        $this->receive('AVZ-1', ['SKU-1' => [10, 0]]);

        $this->api('POST', 'api/locations/B-04-2/block', ['reason' => ''])->assertStatus(422);
        $this->api('POST', 'api/locations/B-04-2/block', ['reason' => 'Raft deteriorat'])->assertOk();
        $this->assertStringContainsString('Raft deteriorat', $this->get($this->url('warehouse/locations'))->assertOk()->getContent());
        $this->api('POST', 'api/stock/putaway', ['product' => 'SKU-1', 'quantity' => 10, 'location' => 'B-04-2'])->assertStatus(422)->assertJsonPath('error', 'Locația B-04-2 e blocată: Raft deteriorat.');

        $this->api('POST', 'api/locations/B-04-2/unblock')->assertOk();
        $this->api('POST', 'api/locations/B-04-2/unblock')->assertStatus(422);
        $this->api('POST', 'api/stock/putaway', ['product' => 'SKU-1', 'quantity' => 10, 'location' => 'B-04-2'])->assertOk();
    }

    public function testGoodsForgottenInReceivingNeedSomeoneAndCanBeFound(): void
    {
        $this->receive('AVZ-1', ['SKU-1' => [10, 0]]); // recepționată la 13:50
        $this->api('POST', 'api/locations/B-04-2/block', ['reason' => 'Inventar în curs'])->assertOk();

        $this->at('15:00');
        $keys = array_column($this->api('GET', 'api/attention')->json('items'), null, 'key');
        $this->assertArrayNotHasKey('warehouse.putaway', $keys, 'sub două ore: încă normal');
        $this->assertSame(['info', 'Locația B-04-2 e blocată'], [$keys['warehouse.blocked']['severity'], $keys['warehouse.blocked']['title']]);

        $this->at('16:00');
        $item = collect($this->api('GET', 'api/attention')->json('items'))->firstWhere('key', 'warehouse.putaway');
        $this->assertSame(['warning', 'Tricouri din bumbac așteaptă depozitarea', 'warehouse/putaway'], [$item['severity'], $item['title'], $item['url']]);

        $stock = collect($this->api('GET', 'api/search?q=sku-1')->json('groups'))->firstWhere('title', 'Stoc');
        $this->assertSame(['SKU-1', 'warehouse?q=SKU-1'], [$stock['hits'][0]['title'], $stock['hits'][0]['url']]);
        $this->assertSame('B-04-2', collect($this->api('GET', 'api/search?q=b-04')->json('groups'))->firstWhere('title', 'Stoc')['hits'][0]['title']);
    }

    public function testWithoutTheWarehouseModuleAReceiptMakesNoStock(): void
    {
        $this->artisan('tms:module', ['firma' => 'test', '--opreste' => ['warehouse']])->assertSuccessful();
        tenancy()->end();

        $this->receive('AVZ-1', ['SKU-1' => [10, 0]]);
        $this->assertSame(0, $this->tenant->run(static fn () => DB::table('stock')->count()));
        $this->get($this->url('warehouse'))->assertNotFound();
    }

    /**
     * O sosire trecută prin poartă, rampă și recepție (prin API), la 13:50.
     *
     * @param array<string, array{0: int, 1: int}> $counts cod → [primit, deteriorat]
     */
    private function receive(string $number, array $counts): void
    {
        $id = (int) $this->tenant->run(static fn () => app(ArrivalRepository::class)->save(Arrival::announce(
            $number, 'Textil Prod SRL', null, new DateTimeImmutable('2026-11-18 13:00:00'), 60, 1, null,
            array_map(static fn (string $code, array $c) => new ArrivalLine($code, $code === 'SKU-1' ? 'Tricouri din bumbac' : 'Prosoape din bumbac', 'BUC', 100), array_keys($counts), $counts),
            new DateTimeImmutable('2026-11-17 15:00:00'),
        ))->id);

        $this->at('13:50');
        $this->api('POST', "api/arrivals/{$id}/check-in", ['plate' => 'B 1 ABC'])->assertOk();
        $this->api('POST', "api/arrivals/{$id}/dock", ['dock' => 1])->assertOk();
        $this->api('POST', "api/arrivals/{$id}/receive", ['lines' => array_map(static fn (array $c) => ['received' => $c[0], 'damaged' => $c[1]], $counts)])->assertOk();
    }

    private function at(string $time): void
    {
        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable("2026-11-18 {$time}:00")));
    }
}
