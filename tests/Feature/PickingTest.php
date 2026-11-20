<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\StockMove;
use Tms\Warehouse\WarehouseRepository;

/**
 * Culegerea, prin HTTP, pe firma de test: două comenzi fixe primesc produse din ERP,
 * pagina le arată fără listă, listele se fac de pe rafturi (ce nu are stoc rămâne
 * lipsă), se culege în zona de expediere și se încarcă (marfa iese din depozit). La
 * „De rezolvat”: comenzile fără listă, lipsurile și listele rămase neculese.
 *
 * @internal
 */
final class PickingTest extends TenantFeatureTestCase
{
    /** @var array{0: string, 1: string} cele mai noi două comenzi fixe */
    private array $orders;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
        $this->orders = $this->tenant->run(static function (): array {
            $warehouse = app(WarehouseRepository::class);
            foreach ([Location::receiving(), Location::dispatch(), Location::rack('A', 1, 1), Location::rack('A', 2, 1)] as $location) {
                $warehouse->saveLocation($location);
            }
            foreach ([['SKU-1', 'Tricouri din bumbac', 6, 'A-01-1'], ['SKU-1', 'Tricouri din bumbac', 20, 'A-02-1']] as $i => [$sku, $name, $qty, $rack]) {
                $at = new DateTimeImmutable("2026-11-17 1{$i}:00:00");
                $warehouse->record(new StockMove($at, MoveKind::Receipt, $sku, $name, 'BUC', $qty, null, Location::RECEIVING, 'AVZ-1', 'Ana Test'));
                $warehouse->record(new StockMove($at, MoveKind::Putaway, $sku, $name, 'BUC', $qty, Location::RECEIVING, $rack, 'AVZ-1', 'Ana Test'));
            }

            [$second, $first] = DB::table('orders')->orderByDesc('received_at')->limit(2)->pluck('number')->all();
            DB::table('orders')->where('number', $first)->update(['lines' => json_encode([
                ['sku' => 'SKU-1', 'name' => 'Tricouri din bumbac', 'qty' => 10],
                ['sku' => 'SKU-2', 'name' => 'Prosoape din bumbac', 'qty' => 5],
                ['name' => 'Transport', 'qty' => 1], // fără cod: nu se culege
            ])]);
            DB::table('orders')->where('number', $second)->update(['lines' => json_encode([['sku' => 'SKU-1', 'name' => 'Tricouri din bumbac', 'qty' => 4]])]);

            return [(string) $first, (string) $second];
        });
    }

    public function testListsAreMadeFromTheRacksAndWhatIsMissingShows(): void
    {
        [$first, $second] = $this->orders;
        $this->assertStringContainsString('2 comenzi fără listă de culegere', $this->get($this->url('warehouse/picking'))->assertOk()->getContent());
        $this->assertSame(['info', '2 comenzi fără listă de culegere'], $this->attention('warehouse.pending'));

        $this->api('POST', 'api/picks/prepare')->assertOk()->assertJson(['prepared' => 2]);
        $this->api('POST', 'api/picks/prepare')->assertOk()->assertJson(['prepared' => 0]);

        $page = $this->get($this->url('warehouse/picking'))->assertOk()->getContent();
        $this->assertStringContainsString('Toate comenzile din ultimele 2 zile au listă de culegere.', $page);
        $this->assertStringContainsString("data-order=\"{$first}\"", $page);
        $this->assertStringContainsString('lipsă stoc', $page);
        $this->assertSame(
            [[$first, 'SKU-1', 'A-01-1', 6.0], [$first, 'SKU-1', 'A-02-1', 4.0], [$first, 'SKU-2', null, 5.0], [$second, 'SKU-1', 'A-02-1', 4.0]],
            $this->tenant->run(static fn () => DB::table('pick_lines')->join('picks', 'picks.id', '=', 'pick_lines.pick_id')
                ->orderBy('picks.id')->orderBy('position')->get(['order_number', 'sku', 'location', 'quantity'])
                ->map(static fn ($l) => [$l->order_number, $l->sku, $l->location, (float) $l->quantity])->all()),
        );

        $this->assertNull($this->attention('warehouse.pending'));
        $this->assertSame(['warning', "Comanda {$first} nu are stoc destul"], $this->attention('warehouse.short'));
        $this->assertNull($this->attention('warehouse.picking'), 'abia făcute');

        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable('2026-11-18 20:00:00')));
        $this->assertSame(['warning', '2 comenzi neculese'], $this->attention('warehouse.picking'));
    }

    public function testPickedGoodsWaitAtDispatchAndLeaveTheWarehouseWhenLoaded(): void
    {
        [$first] = $this->orders;
        $this->api('POST', 'api/picks/prepare')->assertOk();
        $id = (int) $this->tenant->run(static fn () => DB::table('picks')->where('order_number', $first)->value('id'));

        $this->api('POST', "api/picks/{$id}/load")->assertStatus(422)->assertJsonPath('error', "Comanda {$first} e „De cules”: se încarcă doar după culegere.");
        $this->api('POST', "api/picks/{$id}/pick", ['picked' => ['0' => 'șase']])->assertStatus(422);
        $this->api('POST', "api/picks/{$id}/pick", ['picked' => ['1' => 9]])->assertStatus(422);
        $this->api('POST', "api/picks/{$id}/pick", ['picked' => ['1' => 3]])->assertOk()->assertJson(['pick' => ['order' => $first, 'status' => 'picked', 'short' => true]]);

        $page = $this->get($this->url('warehouse/picking'))->assertOk()->getContent();
        $this->assertStringContainsString('incompletă', $page);
        $this->assertSame(9.0, $this->quantityAt(Location::DISPATCH));
        $this->assertSame(17.0, $this->quantityAt('A-02-1'), 'din 20: 3 culese, 4 încă promise celeilalte comenzi');

        $this->api('POST', "api/picks/{$id}/load")->assertOk()->assertJson(['pick' => ['status' => 'loaded']]);
        $this->api('POST', "api/picks/{$id}/pick")->assertStatus(422);
        $this->assertSame(0.0, $this->quantityAt(Location::DISPATCH));

        $moves = $this->get($this->url('warehouse/moves?date=2026-11-18'))->assertOk()->getContent();
        $this->assertStringContainsString('Culegere', $moves);
        $this->assertStringContainsString('Încărcare', $moves);
        $this->assertSame(
            ['pick.done' => 'Ana Test', 'pick.loaded' => 'Ana Test'],
            $this->tenant->run(static fn () => DB::table('history')->where('subject', $first)->orderBy('id')->pluck('user_name', 'action')->all()),
        );
        $this->assertSame(2, $this->tenant->run(static fn () => DB::table('stock_moves')->where('kind', 'dispatch')->whereNull('to_location')->where('reference', $first)->count()));
    }

    public function testMissingGoodsAreCompletedOnceTheyArrive(): void
    {
        [$first] = $this->orders;
        $this->api('POST', 'api/picks/prepare')->assertOk(); // Prosoape: 5 lipsă
        $this->assertNull($this->attention('warehouse.refill'));
        $this->assertStringNotContainsString('Completează lipsurile', $this->get($this->url('warehouse/picking'))->getContent());

        $this->tenant->run(static function () {
            $at = new DateTimeImmutable('2026-11-18 16:30:00');
            app(WarehouseRepository::class)->record(new StockMove($at, MoveKind::Receipt, 'SKU-2', 'Prosoape din bumbac', 'BUC', 8, null, Location::RECEIVING, 'AVZ-2', 'Ana Test'));
            app(WarehouseRepository::class)->record(new StockMove($at, MoveKind::Putaway, 'SKU-2', 'Prosoape din bumbac', 'BUC', 8, Location::RECEIVING, 'A-02-1', 'AVZ-2', 'Ana Test'));
        });
        $this->assertSame(['warning', "Lista comenzii {$first} se poate completa din stoc"], $this->attention('warehouse.refill'));
        $this->assertNull($this->attention('warehouse.short'), 'nu mai e o lipsă fără stoc');
        $page = $this->get($this->url('warehouse/picking'))->getContent();
        $this->assertStringContainsString('Completează lipsurile (1)', $page);
        $this->assertStringContainsString('data-action="refill"', $page);

        $this->api('POST', 'api/picks/refill')->assertOk()->assertJson(['refilled' => 1]);
        $this->assertNull($this->attention('warehouse.refill'));
        $this->assertSame([['SKU-2', 'A-02-1', 5.0]], $this->tenant->run(static fn () => DB::table('pick_lines')->join('picks', 'picks.id', '=', 'pick_lines.pick_id')
            ->where('picks.order_number', $first)->where('sku', 'SKU-2')->get(['sku', 'location', 'quantity'])
            ->map(static fn ($l) => [$l->sku, $l->location, (float) $l->quantity])->all()));
        $id = $this->tenant->run(static fn () => DB::table('picks')->where('order_number', $first)->value('id'));
        $this->api('POST', "api/picks/{$id}/refill")->assertStatus(422)->assertJsonPath('error', "Comanda {$first} nu are lipsuri.");
        $this->assertTrue($this->tenant->run(static fn () => DB::table('history')->where('action', 'pick.refilled')->where('subject', $first)->where('user_name', 'Ana Test')->exists()));
    }

    public function testDispatchListsTheOrdersInTheOrderTheyWerePicked(): void
    {
        [$first, $second] = $this->orders;
        $this->api('POST', 'api/picks/prepare')->assertOk();
        $ids = $this->tenant->run(static fn () => DB::table('picks')->pluck('id', 'order_number')->all());

        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable('2026-11-18 17:20:00')));
        $this->api('POST', "api/picks/{$ids[$second]}/pick")->assertOk();
        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable('2026-11-18 17:40:00')));
        $this->api('POST', "api/picks/{$ids[$first]}/pick")->assertOk();

        $page = (string) $this->get($this->url('warehouse/picking'))->assertOk()->getContent();
        $this->assertLessThan(strpos($page, "data-order=\"{$first}\""), strpos($page, "data-order=\"{$second}\""), 'întâi cea culeasă prima, deși lista ei s-a făcut a doua');
    }

    /** @return array{0: string, 1: string}|null severitatea și titlul semnalului, dacă e */
    private function attention(string $key): ?array
    {
        $item = collect($this->api('GET', 'api/attention')->json('items'))->firstWhere('key', $key);

        return $item === null ? null : [$item['severity'], $item['title']];
    }

    private function quantityAt(string $location): float
    {
        return (float) $this->tenant->run(static fn () => DB::table('stock')->where('location', $location)->sum('quantity'));
    }
}
