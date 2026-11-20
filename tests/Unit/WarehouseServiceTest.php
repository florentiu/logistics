<?php

use Tests\Support\FixedUser;
use Tests\Support\InMemory\InMemoryHistory;
use Tests\Support\InMemory\InMemoryWarehouse;
use Tests\TestCase;
use Tms\History\Action;
use Tms\History\Entry;
use Tms\History\History;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Shared\Actor;
use Tms\Shared\FixedClock;
use Tms\Warehouse\InvalidStockMove;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\StockMove;
use Tms\Warehouse\WarehouseService;

/**
 * Stocul, în memorie: ce intră din recepție (doar marfa bună, o singură dată), unde se
 * sugerează depozitarea, ce nu se poate depozita și blocarea locațiilor.
 *
 * @internal
 */
final class WarehouseServiceTest extends TestCase
{
    private InMemoryWarehouse $warehouse;

    private InMemoryHistory $history;

    private WarehouseService $service;

    protected function setUp(): void
    {
        parent::setUp();
        $this->warehouse = new InMemoryWarehouse();
        $this->history   = new InMemoryHistory();
        $clock           = new FixedClock(new DateTimeImmutable('2026-11-18 12:00:00'));
        $user            = new FixedUser(new Actor(7, 'Ana Test'));
        $this->service   = new WarehouseService($this->warehouse, new History($this->history, $clock, $user), $clock, $user);

        foreach (['A-01-1', 'A-01-2', 'A-02-1'] as $code) {
            [$row, $column, $level] = explode('-', $code);
            $this->warehouse->saveLocation(Location::rack($row, (int) $column, (int) $level));
        }
        $this->warehouse->saveLocation(Location::receiving());
    }

    public function testOnlyGoodGoodsEnterTheReceivingAreaAndOnlyOnce(): void
    {
        $arrival = $this->received(['SKU-1' => [96, 2], 'SKU-2' => [0, 0], 'SKU-3' => [5, 5]]);

        $this->assertSame(1, $this->service->receive($arrival));
        $this->assertSame(0, $this->service->receive($arrival), 'a doua oară: nimic');
        [$item] = $this->service->waiting();
        $this->assertSame(['RECEPTIE', 'SKU-1', 94.0, '10:50'], [$item->location, $item->productCode, $item->quantity, $item->since->format('H:i')]);
        [$move] = $this->warehouse->movesOn($item->since);
        $this->assertSame([MoveKind::Receipt, null, 'AVZ-1', 'Ana Test'], [$move->kind, $move->from, $move->reference, $move->userName]);
    }

    public function testTheSuggestionIsWhereTheProductAlreadyIsOrTheFirstFreeRack(): void
    {
        $this->service->receive($this->received(['SKU-1' => [40, 0], 'SKU-2' => [10, 0]]));
        $this->assertSame('A-01-1', $this->service->suggest('SKU-1')?->code);

        $this->service->putaway('SKU-1', 15, 'A-01-2');
        $this->assertSame('A-01-2', $this->service->suggest('SKU-1')?->code, 'unde e deja');
        $this->assertSame('A-01-1', $this->service->suggest('SKU-2')?->code, 'primul liber');

        $this->service->block('A-01-1', 'Raft deteriorat');
        $this->assertSame('A-02-1', $this->service->suggest('SKU-2')?->code, 'nu pe unul blocat');
    }

    public function testPutawayMovesFromReceivingToARackAndKeepsTheBalance(): void
    {
        $this->service->receive($this->received(['SKU-1' => [40, 0]]));
        $move = $this->service->putaway('SKU-1', 25, 'A-01-1');

        $this->assertSame([MoveKind::Putaway, 'RECEPTIE', 'A-01-1', 25.0], [$move->kind, $move->from, $move->to, $move->quantity]);
        $this->assertSame([['RECEPTIE', 15.0], ['A-01-1', 25.0]], array_map(static fn ($i) => [$i->location, $i->quantity], [$this->service->waiting()[0], $this->warehouse->stockAt('A-01-1')[0]]));

        $this->service->putaway('SKU-1', 15, 'A-01-1');
        $this->assertSame([], $this->service->waiting(), 'recepția se golește');
        $this->assertSame(40.0, $this->warehouse->stockAt('A-01-1')[0]->quantity);

        $putaways = array_values(array_filter($this->history->all(), static fn (Entry $e) => $e->action === Action::StockPutaway));
        $this->assertSame(['SKU-1', 'Tricouri: 25 BUC → A-01-1'], [$putaways[0]->subject, $putaways[0]->description()]);
    }

    public function testWhatCannotBePutAway(): void
    {
        $this->service->receive($this->received(['SKU-1' => [40, 0]]));
        $this->service->block('A-01-2', 'Inventar în curs');

        foreach ([
            'Nu există locația'      => fn () => $this->service->putaway('SKU-1', 1, 'Z-99-9'),
            'Alege un raft'          => fn () => $this->service->putaway('SKU-1', 1, 'RECEPTIE'),
            'e blocată: Inventar'    => fn () => $this->service->putaway('SKU-1', 1, 'A-01-2'),
            'nu e în zona de recepție' => fn () => $this->service->putaway('SKU-9', 1, 'A-01-1'),
            'cel mult 40'            => fn () => $this->service->putaway('SKU-1', 41, 'A-01-1'),
            'cel mult'               => fn () => $this->service->putaway('SKU-1', 0, 'A-01-1'),
            'nu se blochează'        => fn () => $this->service->block('RECEPTIE', 'motiv'),
            'Scrie de ce'            => fn () => $this->service->block('A-01-1', ' '),
            'nu e blocată'           => fn () => $this->service->unblock('A-01-1'),
        ] as $message => $step) {
            try {
                $step();
                $this->fail("Trebuia refuzat: {$message}");
            } catch (InvalidStockMove $e) {
                $this->assertStringContainsString($message, $e->getMessage());
            }
        }
        $this->assertFalse($this->service->unblock('A-01-2')->isBlocked());
        $this->assertInstanceOf(StockMove::class, $this->service->putaway('SKU-1', 1, 'A-01-2'), 'deblocată: se poate din nou');
    }

    /** @param array<string, array{0: int, 1: int}> $counts cod → [primit, deteriorat], din câte 100 anunțate */
    private function received(array $counts): Arrival
    {
        $lines = array_map(static fn (string $code) => new ArrivalLine($code, 'Tricouri', 'BUC', 100), array_keys($counts));
        $at    = new DateTimeImmutable('2026-11-18 10:00:00');

        return Arrival::announce('AVZ-1', 'Textil Prod SRL', null, $at, 60, 1, null, $lines, $at->modify('-1 day'))
            ->checkIn('B 1 ABC', $at)->dockAt(1, $at->modify('+5 minutes'))
            ->receive(array_map(static fn (array $c) => ['received' => (float) $c[0], 'damaged' => (float) $c[1]], $counts), $at->modify('+50 minutes'));
    }
}
