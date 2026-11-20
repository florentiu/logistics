<?php

use Tests\Support\FixedUser;
use Tests\Support\InMemory\InMemoryHistory;
use Tests\Support\InMemory\InMemoryOrders;
use Tests\Support\InMemory\InMemoryPicks;
use Tests\Support\InMemory\InMemoryWarehouse;
use Tests\TestCase;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\History;
use Tms\Orders\Order;
use Tms\Shared\Actor;
use Tms\Shared\FixedClock;
use Tms\Warehouse\InvalidStockMove;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickLine;
use Tms\Warehouse\PickStatus;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\StockMove;

/**
 * Culegerea, în memorie: de pe ce rafturi se ia (cel mai vechi stoc întâi, fără rafturile
 * blocate, fără ce e promis altor liste), ce lipsește, ce comenzi așteaptă listă, apoi
 * culegerea în zona de expediere și ieșirea din depozit la încărcare.
 *
 * @internal
 */
final class PickingServiceTest extends TestCase
{
    private const NOW = '2026-11-20 12:00:00';

    private InMemoryWarehouse $warehouse;

    private InMemoryPicks $picks;

    private InMemoryHistory $history;

    private InMemoryOrders $orders;

    protected function setUp(): void
    {
        parent::setUp();
        $this->warehouse = new InMemoryWarehouse();
        $this->picks     = new InMemoryPicks();
        $this->history   = new InMemoryHistory();
        $this->orders    = new InMemoryOrders([
            self::row('CMD-1', '2026-11-17 09:00:00', ['SKU-1' => 5]),            // mai veche de 2 zile
            self::row('CMD-2', '2026-11-19 09:00:00', ['SKU-1' => 60, 'SKU-2' => 4]),
            self::row('CMD-3', '2026-11-19 10:00:00', []),                         // fără coduri de produs
            self::row('CMD-4', '2026-11-20 08:00:00', ['SKU-1' => 40]),
        ]);

        foreach ([Location::receiving(), Location::dispatch(), Location::rack('A', 1, 1), Location::rack('A', 2, 1), Location::rack('B', 1, 1)] as $location) {
            $this->warehouse->saveLocation($location);
        }
        $this->shelve('SKU-1', 30, 'A-01-1', '2026-11-16 10:00');  // cel mai vechi
        $this->shelve('SKU-1', 50, 'A-02-1', '2026-11-18 10:00');
        $this->shelve('SKU-1', 70, 'B-01-1', '2026-11-15 10:00');  // și mai vechi, dar raftul se blochează
        $this->warehouse->saveLocation($this->warehouse->location('B-01-1')?->block('Inventar în curs') ?? throw new LogicException());
        $this->receiveOnly('SKU-1', 500);                           // în recepție: încă nu e pe raft
    }

    public function testTheListTakesTheOldestStockFromFreeRacksAndShowsWhatIsMissing(): void
    {
        $pick = $this->service()->prepare($this->order('CMD-2'));

        $this->assertSame([1, PickStatus::Open, 'Client CMD-2'], [$pick->id, $pick->status, $pick->client]);
        $this->assertSame([
            ['SKU-1', 'A-01-1', 30.0],
            ['SKU-1', 'A-02-1', 30.0],
            ['SKU-2', null, 4.0],    // niciun stoc: lipsă
        ], self::lines($pick->lines));
        $this->assertTrue($pick->isShort());
        $this->assertSame('BUC', $pick->lines[0]->unit, 'unitatea din stoc');
    }

    public function testWhatIsPromisedToAnotherListIsNotGivenAgain(): void
    {
        $this->service()->prepare($this->order('CMD-2'));
        $second = $this->service()->prepare($this->order('CMD-4'));

        $this->assertSame([['SKU-1', 'A-02-1', 20.0], ['SKU-1', null, 20.0]], self::lines($second->lines), 'pe A-02-1 mai sunt 20 nepromise');

        $this->service()->pick(1);
        $this->assertSame(['A-02-1|SKU-1' => 20.0], $this->picks->reserved(), 'după culegere, doar ce e încă de cules e promis');
    }

    public function testPendingOrdersAreTheRecentOnesWithProductsAndNoList(): void
    {
        $service = $this->service();
        $this->assertSame(['CMD-2', 'CMD-4'], array_map(static fn ($o) => $o->number, $service->pending()));

        $this->assertSame(2, $service->prepareAll());
        $this->assertSame([], $service->pending());
        $this->assertSame(0, $service->prepareAll(), 'a doua oară: nimic');

        foreach ([
            'are deja listă'     => fn () => $service->prepare($this->order('CMD-2')),
            'nu are produse'     => fn () => $service->prepare($this->order('CMD-3')),
        ] as $message => $step) {
            $this->assertRefused($message, $step);
        }
    }

    public function testPickingMovesTheGoodsToDispatchAndLoadingTakesThemOut(): void
    {
        $service = $this->service();
        $service->prepare($this->order('CMD-2'));

        $picked = $service->pick(1, [1 => 25]); // de pe A-02-1 s-au luat doar 25 din 30
        $this->assertSame([PickStatus::Picked, 'Ana Test', '12:00'], [$picked->status, $picked->picker, $picked->pickedAt?->format('H:i')]);
        $this->assertSame([30.0, 25.0, 0.0], array_map(static fn (PickLine $l) => $l->picked, $picked->lines));
        $this->assertSame([], $this->warehouse->stockAt('A-01-1'), 'raftul s-a golit');
        $this->assertSame(25.0, $this->warehouse->stockAt('A-02-1')[0]->quantity);
        $this->assertSame(55.0, $this->quantityAt(Location::DISPATCH));

        $loaded = $service->load(1);
        $this->assertSame([PickStatus::Loaded, '12:00'], [$loaded->status, $loaded->loadedAt?->format('H:i')]);
        $this->assertSame([], $this->warehouse->stockAt(Location::DISPATCH), 'a plecat din depozit');

        $moves = array_reverse($this->warehouse->movesOn(new DateTimeImmutable(self::NOW)));
        $this->assertSame([
            [MoveKind::Pick, 'A-01-1', Location::DISPATCH, 30.0],
            [MoveKind::Pick, 'A-02-1', Location::DISPATCH, 25.0],
            [MoveKind::Dispatch, Location::DISPATCH, null, 30.0],
            [MoveKind::Dispatch, Location::DISPATCH, null, 25.0],
        ], array_map(static fn (StockMove $m) => [$m->kind, $m->from, $m->to, $m->quantity], $moves));
        $this->assertSame(['CMD-2', 'Ana Test'], [$moves[0]->reference, $moves[0]->userName]);

        $entries = array_map(static fn (Entry $e) => [$e->action, $e->subject, $e->description()], $this->history->all());
        $this->assertSame([
            [Action::PickDone, 'CMD-2', '2 produse culese · lipsă: Tricouri, Prosoape'],
            [Action::PickLoaded, 'CMD-2', 'Client CMD-2'],
        ], $entries);
    }

    public function testEachStepOnlyFromTheStepBefore(): void
    {
        $service = $this->service();
        $service->prepare($this->order('CMD-2'));

        $this->assertRefused('se încarcă doar după culegere', fn () => $service->load(1));
        $this->assertRefused('se culeg între 0 și 30', fn () => $service->pick(1, [0 => 31]));
        $this->assertRefused('se culeg între 0 și 30', fn () => $service->pick(1, [0 => -1]));
        $this->assertRefused('Nu există lista de culegere 9', fn () => $service->pick(9));

        $service->pick(1);
        $this->assertRefused('nu mai e de cules', fn () => $service->pick(1));
        $service->load(1);
        $this->assertRefused('se încarcă doar după culegere', fn () => $service->load(1));
    }

    public function testMissingGoodsAreLookedForAgainOnceTheyArrive(): void
    {
        $service = $this->service();
        $service->prepare($this->order('CMD-2')); // Prosoape: 4 lipsă
        $this->assertRefused('Încă nu e stoc liber pentru: Prosoape.', fn () => $service->refill(1));
        $this->assertSame([], $service->refillable());

        $this->shelve('SKU-2', 3, 'A-02-1', '2026-11-20 11:00');
        $this->assertSame(['CMD-2'], array_map(static fn ($p) => $p->orderNumber, $service->refillable()));
        $pick = $service->refill(1);
        $this->assertSame([['SKU-1', 'A-01-1', 30.0], ['SKU-1', 'A-02-1', 30.0], ['SKU-2', 'A-02-1', 3.0], ['SKU-2', null, 1.0]], self::lines($pick->lines));
        $this->assertSame([PickStatus::Open, true], [$pick->status, $pick->isShort()]);

        $this->shelve('SKU-2', 5, 'A-01-1', '2026-11-20 11:30');
        $pick = $service->refill(1);
        $this->assertSame([['SKU-1', 'A-01-1', 30.0], ['SKU-1', 'A-02-1', 30.0], ['SKU-2', 'A-02-1', 3.0], ['SKU-2', 'A-01-1', 1.0]], self::lines($pick->lines));
        $this->assertFalse($pick->isShort());
        $this->assertRefused('Comanda CMD-2 nu are lipsuri.', fn () => $service->refill(1));

        $refills = array_values(array_filter($this->history->all(), static fn (Entry $e) => $e->action === Action::PickRefilled));
        $this->assertSame(['Încă lipsă: Prosoape', 'Toată din stoc'], array_map(static fn (Entry $e) => $e->description(), $refills));
    }

    public function testARefillAddsToTheRackAlreadyOnTheListAndOnlyWhileItIsToBePicked(): void
    {
        $service = $this->service();
        $service->prepareAll(); // CMD-4: 20 de pe A-02-1, 20 lipsă
        $this->shelve('SKU-1', 50, 'A-02-1', '2026-11-20 11:00');

        $this->assertSame(1, $service->refillAll());
        $this->assertSame([['SKU-1', 'A-02-1', 40.0]], self::lines($this->picks->find(2)?->lines ?? []), 'același raft: un singur rând');
        $this->assertSame(0, $service->refillAll(), 'nimic de completat');

        $service->pick(1);
        $this->assertRefused('Comanda CMD-2 e „La expediere”: nu se mai completează.', fn () => $service->refill(1));
    }

    public function testNothingMovesWhenTheShelfNoLongerHasTheGoods(): void
    {
        $service = $this->service();
        $service->prepare($this->order('CMD-2'));
        // cineva a luat de pe A-02-1 între timp (de exemplu o corectură de inventar)
        $this->warehouse->record(new StockMove(new DateTimeImmutable(self::NOW), MoveKind::Dispatch, 'SKU-1', 'Tricouri', 'BUC', 40, 'A-02-1', null, 'INV-1', 'Ana Test'));

        $this->assertRefused('Pe A-02-1 sunt doar 10 BUC de Tricouri', fn () => $service->pick(1));
        $this->assertSame(30.0, $this->warehouse->stockAt('A-01-1')[0]->quantity, 'nimic mutat de pe celelalte rafturi');
        $this->assertSame(PickStatus::Open, $this->picks->find(1)?->status);
        $this->assertSame([], $this->history->all());
    }

    private function service(): PickingService
    {
        $clock = new FixedClock(new DateTimeImmutable(self::NOW));
        $user  = new FixedUser(new Actor(7, 'Ana Test'));

        return new PickingService($this->warehouse, $this->picks, $this->orders, new History($this->history, $clock, $user), $clock, $user);
    }

    private function order(string $number): Order
    {
        return $this->orders->find($number) ?? throw new LogicException("Nu e în test: {$number}");
    }

    /** Marfa intrată în recepție și pusă pe raft la ora dată. */
    private function shelve(string $sku, float $quantity, string $rack, string $at): void
    {
        $this->receiveOnly($sku, $quantity, $at);
        $this->warehouse->record(new StockMove(new DateTimeImmutable($at), MoveKind::Putaway, $sku, self::productName($sku), 'BUC', $quantity, Location::RECEIVING, $rack, 'AVZ-1', 'Ana Test'));
    }

    private function receiveOnly(string $sku, float $quantity, string $at = '2026-11-19 10:00'): void
    {
        $this->warehouse->record(new StockMove(new DateTimeImmutable($at), MoveKind::Receipt, $sku, self::productName($sku), 'BUC', $quantity, null, Location::RECEIVING, 'AVZ-1', 'Ana Test'));
    }

    private function quantityAt(string $location): float
    {
        return array_sum(array_map(static fn (StockItem $i) => $i->quantity, $this->warehouse->stockAt($location)));
    }

    /** @param callable(): mixed $step */
    private function assertRefused(string $message, callable $step): void
    {
        try {
            $step();
            $this->fail("Trebuia refuzat: {$message}");
        } catch (InvalidStockMove $e) {
            $this->assertStringContainsString($message, $e->getMessage());
        }
    }

    /**
     * @param list<PickLine> $lines
     *
     * @return list<array{0: string, 1: ?string, 2: float}>
     */
    private static function lines(array $lines): array
    {
        return array_map(static fn (PickLine $l) => [$l->sku, $l->location, $l->quantity], $lines);
    }

    private static function productName(string $sku): string
    {
        return ['SKU-1' => 'Tricouri', 'SKU-2' => 'Prosoape'][$sku] ?? $sku;
    }

    /**
     * Un rând de comandă ca în tabela orders, cu produsele date (cod → cantitate).
     *
     * @param array<string, int> $products
     *
     * @return array<string, mixed>
     */
    private static function row(string $number, string $receivedAt, array $products): array
    {
        $lines = array_map(static fn (string $sku, int $qty) => ['sku' => $sku, 'name' => self::productName($sku), 'qty' => $qty], array_keys($products), $products);

        return [
            'number'   => $number, 'received_at' => $receivedAt, 'client' => "Client {$number}",
            'city'     => 'București', 'county' => 'B', 'zone' => 'bucuresti-ilfov', 'lat' => 44.4268, 'lng' => 26.1025,
            'packages' => [['l' => 60, 'w' => 40, 'h' => 40, 'kg' => 7]],
            'lines'    => $products === [] ? [['name' => 'Servicii de montaj', 'qty' => 1]] : $lines,
        ];
    }
}
