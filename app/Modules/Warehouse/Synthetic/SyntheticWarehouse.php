<?php

namespace App\Modules\Warehouse\Synthetic;

use App\Modules\Modules;
use App\Synthetic\StartsBeforeSales;
use App\Synthetic\Timeline;
use DateTimeImmutable;
use Illuminate\Contracts\Container\Container;
use Tms\Inbound\ArrivalRepository;
use Tms\Orders\OrderRepository;
use Tms\Warehouse\InvalidStockMove;
use Tms\Warehouse\Location;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\WarehouseRepository;
use Tms\Warehouse\WarehouseService;

/**
 * Depozitul sintetic: patru rânduri de rafturi (A–D, câte 10 coloane pe 3 niveluri), cu
 * două locații blocate, dacă firma nu are încă rafturi. Marfa intră din recepțiile
 * Sosirilor (și cele de dinaintea depozitului, recuperate o dată), se pune pe rafturi,
 * se culege pentru comenzi și se încarcă, prin WarehouseService și PickingService.
 * Începe odată cu Sosirile, înaintea comenzilor (StartsBeforeSales).
 */
final class SyntheticWarehouse implements StartsBeforeSales
{
    private const ROWS = ['A', 'B', 'C', 'D'];

    private const COLUMNS = 10;

    private const LEVELS = 3;

    private const BLOCKED = ['B-04-2' => 'Raft deteriorat, așteaptă reparația', 'D-09-3' => 'Inventar în curs'];

    /** Cel mai târziu după câte minute de la recepție se depozitează. */
    private const LATEST = 540;

    public function __construct(
        private readonly WarehouseRepository $warehouse,
        private readonly ArrivalRepository $arrivals,
        private readonly OrderRepository $orders,
        private readonly Modules $modules,
    ) {
    }

    public function receive(Timeline $timeline): ?string
    {
        $report = [];
        if (! array_any($this->warehouse->locations(), static fn (Location $l) => $l->isRack())) {
            foreach (self::ROWS as $row) {
                for ($column = 1; $column <= self::COLUMNS; $column++) {
                    for ($level = 1; $level <= self::LEVELS; $level++) {
                        $location = Location::rack($row, $column, $level);
                        $this->warehouse->saveLocation(isset(self::BLOCKED[$location->code]) ? $location->block(self::BLOCKED[$location->code]) : $location);
                    }
                }
            }
            $report[] = count(self::ROWS) * self::COLUMNS * self::LEVELS . ' locații';
        }

        // recepțiile de dinaintea depozitului (sau făcute cât a fost oprit): o singură dată, la ora lor
        $received = 0;
        foreach ($timeline->days() as $day) {
            foreach ($this->arrivals->ofDay($day->format('Y-m-d')) as $arrival) {
                if ($arrival->receivedAt !== null && $timeline->covers($arrival->receivedAt)) {
                    $received += $timeline->at($arrival->receivedAt, static fn (Container $app) => $app->make(WarehouseService::class)->receive($arrival));
                }
            }
        }
        if ($received > 0) {
            $report[] = "{$received} intrări din recepții";
        }

        return $report === [] ? null : 'Depozit: ' . implode(', ', $report);
    }

    /**
     * Ce fac oamenii din depozit, în ordinea orelor: fiecare recepție se pune pe rafturi
     * (de obicei după 20–120 de minute, uneori după 5–9 ore); fiecare comandă cu produse
     * primește lista de culegere (după 10–40 de minute), se culege (după 45–180; înainte,
     * lipsurile se caută din nou în stoc) și se
     * încarcă: seara, dacă a venit dimineața, altfel a doua zi dimineață. Cu modulul
     * Încărcare pornit, încărcarea e a lui (pe curse, din planul confirmat), nu pe comandă.
     */
    public function operate(Timeline $timeline): ?string
    {
        $steps = [];
        foreach ($this->warehouse->receiptsBetween($timeline->from->modify('-' . self::LATEST . ' minutes'), $timeline->until) as $receipt) {
            $random = $timeline->random("putaway|{$receipt->reference}|{$receipt->productCode}");
            $steps[] = [$receipt->at->modify('+' . ($random->getInt(1, 100) <= 12 ? $random->getInt(300, self::LATEST) : $random->getInt(20, 120)) . ' minutes'), 'putaway', static function (Container $app) use ($receipt) {
                $service = $app->make(WarehouseService::class);
                $waiting = array_find($service->waiting(), static fn (StockItem $i) => $i->productCode === $receipt->productCode)
                    ?? throw new InvalidStockMove('Depozitat deja (de mână).');
                $target  = $service->suggest($receipt->productCode) ?? throw new InvalidStockMove('Niciun raft liber.');
                $service->putaway($receipt->productCode, min($receipt->quantity, $waiting->quantity), $target->code);
            }];
        }

        $since   = $timeline->from->modify('-2 days')->format('Y-m-d H:i:s'); // o comandă se încarcă cel târziu a doua zi
        $byOrder = ! $this->modules->isEnabled('loading'); // cu Încărcarea pornită, se încarcă pe curse
        foreach ($this->orders->between($since, $timeline->until->format('Y-m-d H:i:s')) as $order) {
            if ($order->products() === []) {
                continue; // fără coduri de produs: nu se culege din depozit
            }
            $random   = $timeline->random("pick|{$order->number}");
            $received = new DateTimeImmutable($order->receivedAt);
            $loaded   = (int) $received->format('G') < 12
                ? $received->setTime(17, 0)->modify('+' . $random->getInt(0, 90) . ' minutes')
                : $received->modify('+1 day')->setTime(8, 0)->modify('+' . $random->getInt(0, 120) . ' minutes');
            $number   = $order->number;
            $steps[]  = [$received->modify('+' . $random->getInt(10, 40) . ' minutes'), 'list', static fn (Container $app) => $app->make(PickingService::class)->prepare($order)];
            $steps[]  = [$received->modify('+' . $random->getInt(45, 180) . ' minutes'), 'pick', static function (Container $app) use ($number) {
                $picking = $app->make(PickingService::class);
                $id      = self::pickOf($app, $number, PickStatus::Open);
                try {
                    $picking->refill($id); // înainte de culegere: ce lipsea, poate a intrat între timp
                } catch (InvalidStockMove) {
                    // nimic de completat
                }
                $picking->pick($id);
            }];
            if ($byOrder) {
                $steps[] = [$loaded, 'load', static fn (Container $app) => $app->make(PickingService::class)->load(self::pickOf($app, $number, PickStatus::Picked))];
            }
        }

        $steps = array_values(array_filter($steps, static fn (array $step) => $timeline->covers($step[0])));
        usort($steps, static fn (array $a, array $b) => $a[0] <=> $b[0]); // în ordinea în care s-au întâmplat

        $done = array_fill_keys(['putaway', 'list', 'pick', 'load'], 0);
        $skipped = 0;
        foreach ($steps as [$at, $kind, $work]) {
            try {
                $timeline->at($at, $work);
                $done[$kind]++;
            } catch (InvalidStockMove) {
                $skipped++; // făcut de mână între timp, niciun raft liber sau nimic de cules: rămâne cum e (apare la „De rezolvat”)
            }
        }

        if (array_sum($done) === 0 && $skipped === 0) {
            return null;
        }

        return "Depozit: {$done['putaway']} depozitări, {$done['list']} liste de culegere, {$done['pick']} culese" . ($byOrder ? ", {$done['load']} încărcate" : '') . ($skipped ? "; {$skipped} săriți" : '');
    }

    /** Id-ul listei de culegere a comenzii, dacă e în starea dată (altfel pasul se sare). */
    private static function pickOf(Container $app, string $orderNumber, PickStatus $status): int
    {
        $pick = $app->make(PickRepository::class)->forOrder($orderNumber);
        if ($pick === null || $pick->status !== $status || $pick->id === null) {
            throw new InvalidStockMove("Lista comenzii {$orderNumber} nu e „{$status->title()}”.");
        }

        return $pick->id;
    }
}
