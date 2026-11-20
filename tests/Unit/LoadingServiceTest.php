<?php

use Tests\Support\FixedUser;
use Tests\Support\InMemory\InMemoryFleet;
use Tests\Support\InMemory\InMemoryHistory;
use Tests\Support\InMemory\InMemoryLoads;
use Tests\Support\InMemory\InMemoryOrders;
use Tests\Support\InMemory\InMemoryPicks;
use Tests\Support\InMemory\InMemoryPlans;
use Tests\Support\InMemory\InMemorySettings;
use Tests\Support\InMemory\InMemoryWarehouse;
use Tests\Support\MovableClock;
use Tests\TestCase;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\History;
use Tms\Loading\InvalidLoad;
use Tms\Loading\Load;
use Tms\Loading\LoadingService;
use Tms\Loading\LoadOrder;
use Tms\Loading\LoadStatus;
use Tms\Orders\Order;
use Tms\Planning\PlannedOrder;
use Tms\Settings\SettingsStore;
use Tms\Shared\Actor;
use Tms\Transport\Method;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickStatus;
use Tms\Warehouse\StockMove;

/**
 * Încărcarea pe curse, în memorie: încărcăturile planului confirmat (mașinile, cu
 * ultima oprire întâi, apoi transportatorii), starea lor după culegere, încărcarea
 * (doar când tot e cules; marfa iese din depozit) și ce rămâne scris.
 *
 * @internal
 */
final class LoadingServiceTest extends TestCase
{
    private const PLAN = '2026-11-19';

    private InMemoryOrders $orders;

    private InMemoryPlans $plans;

    private InMemoryPicks $picks;

    private InMemoryWarehouse $warehouse;

    private InMemoryHistory $history;

    private MovableClock $clock;

    private SettingsStore $settings;

    private InMemoryLoads $loads;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loads     = new InMemoryLoads();
        $this->clock     = new MovableClock(new DateTimeImmutable('2026-11-19 18:30:00'));
        $this->history   = new InMemoryHistory();
        $this->picks     = new InMemoryPicks();
        $this->plans     = new InMemoryPlans();
        $this->settings  = new SettingsStore(new InMemorySettings(), $this->clock);
        $this->warehouse = new InMemoryWarehouse();
        $this->orders    = new InMemoryOrders([
            self::row('CMD-1', ['SKU-1' => 5], parcels: 2),
            self::row('CMD-2', ['SKU-1' => 3]),
            self::row('CMD-3', ['SKU-1' => 4], parcels: 3),
            self::row('CMD-4', []),                // fără produse din depozit
            self::row('CMD-5', ['SKU-1' => 1]),
        ]);

        foreach ([Location::receiving(), Location::dispatch(), Location::rack('A', 1, 1)] as $location) {
            $this->warehouse->saveLocation($location);
        }
        $at = new DateTimeImmutable('2026-11-18 10:00');
        $this->warehouse->record(new StockMove($at, MoveKind::Receipt, 'SKU-1', 'Tricouri', 'BUC', 100, null, Location::RECEIVING, 'AVZ-1', 'Ana Test'));
        $this->warehouse->record(new StockMove($at, MoveKind::Putaway, 'SKU-1', 'Tricouri', 'BUC', 100, Location::RECEIVING, 'A-01-1', 'AVZ-1', 'Ana Test'));

        $carrier = $this->settings->load()->rules->carriers->find('platforma');
        $this->plans->saveSnapshot(self::PLAN, $this->clock->now(), [
            $this->planned('CMD-1', Method::Flota, vehicle: 'V2', stop: 1),
            $this->planned('CMD-2', Method::Flota, vehicle: 'V2', stop: 2),
            $this->planned('CMD-5', Method::Flota, vehicle: 'V1', stop: 1),
            $this->planned('CMD-4', Method::Curierat, carrier: $carrier),
            $this->planned('CMD-3', Method::Curierat, carrier: $carrier),
        ]);
        $this->picking()->prepareAll(); // toate cele cu produse au listă (de cules)
    }

    public function testTheLoadsAreTheTripsThenTheCarriersWithTheLastStopFirst(): void
    {
        $loads = $this->service()->loads(self::PLAN);

        $this->assertSame(['flota:V1', 'flota:V2', 'platforma'], array_map(static fn (Load $l) => $l->key, $loads), 'mașinile după număr, apoi transportatorii');
        $this->assertSame(['B 01 TMS', 'B 02 TMS', 'Platformă curierat'], array_map(static fn (Load $l) => $l->title, $loads));
        $this->assertSame(['CMD-2', 'CMD-1'], self::numbers($loads[1]), 'ultima oprire intră prima');
        $this->assertSame(['CMD-3', 'CMD-4'], self::numbers($loads[2]));
        $this->assertSame([true, true, false], array_map(static fn (Load $l) => $l->isFleet(), $loads));

        $this->assertSame([LoadStatus::Picking, 3], [$loads[1]->status(), $loads[1]->parcels()]);
        $this->assertSame(['De cules', 'Fără produse din depozit'], array_map(static fn (LoadOrder $o) => $o->state(), $loads[2]->orders));
        $this->assertSame([], $this->service()->loads('2026-11-18'), 'zi neconfirmată: nimic');
    }

    public function testALoadLeavesOnlyWhenEverythingIsPickedAndTakesTheGoodsOut(): void
    {
        $service = $this->service();
        $this->assertRefused('B 02 TMS: 2 comenzi nu sunt culese (CMD-2, CMD-1). Culege-le întâi.', fn () => $service->load(self::PLAN, 'flota:V2'));

        $this->pick('CMD-1');
        $this->assertRefused('B 02 TMS: comanda CMD-2 nu e culeasă. Culege-o întâi.', fn () => $service->load(self::PLAN, 'flota:V2'));
        $this->pick('CMD-2');
        $this->assertSame(LoadStatus::Ready, $service->loads(self::PLAN)[1]->status());
        $this->assertSame(8.0, $this->warehouse->stockAt(Location::DISPATCH)[0]->quantity);

        $this->clock->moveTo('2026-11-20 07:00:00');
        $load = $service->load(self::PLAN, 'flota:V2');
        $this->assertSame([LoadStatus::Loaded, '07:00', 'Ana Test', 2, 3], [$load->status(), $load->loaded?->at->format('H:i'), $load->loaded?->by, $load->loaded?->orders, $load->loaded?->parcels]);
        $this->assertSame([PickStatus::Loaded, PickStatus::Loaded], array_map(static fn (LoadOrder $o) => $o->pick?->status, $load->orders));
        $this->assertSame([], $this->warehouse->stockAt(Location::DISPATCH), 'a ieșit din depozit');

        $last = $this->history->all()[array_key_last($this->history->all())];
        $this->assertSame([Action::LoadDone, 'B 02 TMS', '2 comenzi, 3 colete · planul din 19.11.2026'], [$last->action, $last->subject, $last->description()]);
        $this->assertSame(2, count(array_filter($this->history->all(), static fn (Entry $e) => $e->action === Action::PickLoaded)), 'și fiecare comandă, în istoric');

        $this->assertRefused('B 02 TMS e încărcată deja (la 07:00, de Ana Test).', fn () => $service->load(self::PLAN, 'flota:V2'));
        $this->assertRefused('Nu există încărcătura aceasta în planul confirmat din 19.11.2026.', fn () => $service->load(self::PLAN, 'flota:V9'));
    }

    public function testAnOrderLoadedOnItsOwnOrWithNothingToPickDoesNotHoldTheLoad(): void
    {
        $this->pick('CMD-3');
        $id = $this->picks->forOrder('CMD-3')?->id ?? throw new LogicException();
        $this->picking()->load($id); // încărcată pe comandă, din Culegere

        $load = $this->service()->load(self::PLAN, 'platforma');

        $this->assertSame(LoadStatus::Loaded, $load->status());
        $dispatches = array_filter($this->warehouse->movesOn($this->clock->now()), static fn (StockMove $m) => $m->kind === MoveKind::Dispatch);
        $this->assertCount(1, $dispatches, 'marfa comenzii a ieșit o singură dată');
    }

    public function testTheCurrentPlanIsTheLastOneConfirmedUntilToday(): void
    {
        $this->plans->saveSnapshot('2026-11-21', $this->clock->now(), []); // mâine, confirmat dinainte
        $this->clock->moveTo('2026-11-20 07:00:00');

        $this->assertSame(self::PLAN, $this->service()->currentDay());
    }

    private function service(): LoadingService
    {
        $fleet = new InMemoryFleet([
            ['id' => 'V2', 'sort' => 1, 'plate' => 'B 02 TMS', 'type' => 'duba', 'cargo_l' => 420, 'cargo_w' => 200, 'cargo_h' => 200, 'driver' => 'Ion'],
            ['id' => 'V1', 'sort' => 2, 'plate' => 'B 01 TMS', 'type' => 'duba', 'cargo_l' => 420, 'cargo_w' => 200, 'cargo_h' => 200, 'driver' => null],
        ]);

        return new LoadingService($this->plans, $this->orders, $this->picks, $this->picking(), $fleet, $this->settings, $this->loads, $this->historyService(), $this->clock, self::user());
    }

    private function picking(): PickingService
    {
        return new PickingService($this->warehouse, $this->picks, $this->orders, $this->historyService(), $this->clock, self::user());
    }

    private function historyService(): History
    {
        return new History($this->history, $this->clock, self::user());
    }

    private function pick(string $orderNumber): void
    {
        $this->picking()->pick($this->picks->forOrder($orderNumber)?->id ?? throw new LogicException("Fără listă: {$orderNumber}"));
    }

    private function planned(string $number, Method $method, ?string $vehicle = null, ?int $stop = null, ?Tms\Transport\Carrier $carrier = null): PlannedOrder
    {
        $order = $this->orders->find($number) ?? throw new LogicException($number);

        return new PlannedOrder($order, $method, $carrier, '', 10, false, false, null, $vehicle, $stop, false, null, 0);
    }

    /** @param callable(): mixed $step */
    private function assertRefused(string $message, callable $step): void
    {
        try {
            $step();
            $this->fail("Trebuia refuzat: {$message}");
        } catch (InvalidLoad $e) {
            $this->assertSame($message, $e->getMessage());
        }
    }

    private static function user(): FixedUser
    {
        return new FixedUser(new Actor(7, 'Ana Test'));
    }

    /** @return list<string> */
    private static function numbers(Load $load): array
    {
        return array_map(static fn (LoadOrder $o) => $o->order->number, $load->orders);
    }

    /**
     * O comandă primită pe 19.11, cu produsele date (cod → cantitate) și coletele ei.
     *
     * @param array<string, int> $products
     *
     * @return array<string, mixed>
     */
    private static function row(string $number, array $products, int $parcels = 1): array
    {
        return [
            'number'   => $number, 'received_at' => '2026-11-19 09:00:00', 'client' => "Client {$number}",
            'city'     => 'București', 'county' => 'B', 'zone' => 'bucuresti-ilfov', 'lat' => 44.4268, 'lng' => 26.1025,
            'packages' => array_fill(0, $parcels, ['l' => 60, 'w' => 40, 'h' => 40, 'kg' => 7]),
            'lines'    => $products === []
                ? [['name' => 'Servicii de montaj', 'qty' => 1]]
                : array_map(static fn (string $sku, int $qty) => ['sku' => $sku, 'name' => 'Tricouri', 'qty' => $qty], array_keys($products), $products),
        ];
    }
}
