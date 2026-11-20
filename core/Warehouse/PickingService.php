<?php

namespace Tms\Warehouse;

use Tms\History\Action;
use Tms\History\History;
use Tms\Orders\Order;
use Tms\Orders\OrderRepository;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;

/**
 * Culegerea comenzilor din depozit. Lista unei comenzi ia fiecare produs de pe rafturile
 * unde e (cel mai vechi stoc întâi, fără rafturile blocate și fără ce e promis deja
 * altor liste); ce nu ajunge rămâne „lipsă stoc”. Culegerea mută marfa de pe raft în
 * zona de expediere, încărcarea o scoate din depozit. Totul prin registrul de stoc;
 * culegerea și încărcarea, și în istoric.
 */
final readonly class PickingService
{
    /** Din câte zile în urmă se caută comenzile fără listă. */
    public const HORIZON_DAYS = 2;

    private const EPSILON = 0.0005;

    public function __construct(
        private WarehouseRepository $warehouse,
        private PickRepository $picks,
        private OrderRepository $orders,
        private History $history,
        private Clock $clock,
        private CurrentUser $user,
    ) {
    }

    /** @return list<Order> comenzile recente cu produse de cules și fără listă, cele mai vechi întâi */
    public function pending(): array
    {
        $since  = $this->clock->now()->modify('-' . self::HORIZON_DAYS . ' days')->setTime(0, 0)->format('Y-m-d H:i:s');
        $orders = array_values(array_filter($this->orders->between($since, null), static fn (Order $o) => $o->products() !== []));
        $done   = array_flip($this->picks->withPicks(array_map(static fn (Order $o) => $o->number, $orders)));

        return array_values(array_filter($orders, static fn (Order $o) => ! isset($done[$o->number])));
    }

    /** Lista de culegere a unei comenzi, cu rafturile alese acum. */
    public function prepare(Order $order): Pick
    {
        if ($this->picks->forOrder($order->number) !== null) {
            throw new InvalidStockMove("Comanda {$order->number} are deja listă de culegere.");
        }
        $reserved = $this->picks->reserved();
        $lines    = [];
        foreach ($order->products() as $product) {
            $need  = $product['quantity'];
            $stock = $this->warehouse->stockOf($product['sku']);
            $unit  = $stock[0]->unit ?? '';
            foreach ($stock as $item) {
                $location = $this->warehouse->location($item->location);
                $key      = "{$item->location}|{$item->productCode}";
                $free     = $item->quantity - ($reserved[$key] ?? 0.0);
                if ($location === null || ! $location->isRack() || $location->isBlocked() || $free <= self::EPSILON) {
                    continue;
                }
                $take           = min($need, $free);
                $lines[]        = new PickLine($product['sku'], $product['name'], $unit, round($take, 3), $item->location);
                $reserved[$key] = ($reserved[$key] ?? 0.0) + $take;
                $need          -= $take;
                if ($need <= self::EPSILON) {
                    break;
                }
            }
            if ($need > self::EPSILON) {
                $lines[] = new PickLine($product['sku'], $product['name'], $unit, round($need, 3), null); // fără stoc
            }
        }

        return $this->picks->save(Pick::prepare($order->number, $order->client, $lines, $this->clock->now()));
    }

    /** @return int câte liste s-au făcut (pentru toate comenzile fără listă) */
    public function prepareAll(): int
    {
        $pending = $this->pending();
        foreach ($pending as $order) {
            $this->prepare($order);
        }

        return count($pending);
    }

    /**
     * S-a cules: de pe fiecare raft în zona de expediere.
     *
     * @param array<int, float> $picked poziția rândului → cât s-a cules (lipsă = tot)
     */
    public function pick(int $id, array $picked = []): Pick
    {
        $pick = $this->get($id)->pick($picked, $this->user->actor()->name, $this->clock->now());
        foreach ($pick->lines as $line) {
            if ($line->location === null || ($line->picked ?? 0.0) <= 0) {
                continue;
            }
            $onShelf = array_find($this->warehouse->stockAt($line->location), static fn (StockItem $i) => $i->productCode === $line->sku);
            if ($onShelf === null || $onShelf->quantity + self::EPSILON < $line->picked) {
                throw new InvalidStockMove("Pe {$line->location} sunt doar " . ($onShelf->quantity ?? 0) . " {$line->unit} de {$line->name}.");
            }
        }
        foreach ($pick->lines as $line) {
            if ($line->location !== null && ($line->picked ?? 0.0) > 0) {
                $this->move(MoveKind::Pick, $line, $line->location, Location::DISPATCH, $pick);
            }
        }
        $saved = $this->picks->save($pick);
        $this->history->record(Action::PickDone, $pick->orderNumber, [
            'lines' => count(array_filter($pick->lines, static fn (PickLine $l) => ($l->picked ?? 0.0) > 0)),
            'short' => array_values(array_map(static fn (PickLine $l) => $l->name, array_filter($pick->lines, static fn (PickLine $l) => ($l->picked ?? 0.0) < $l->quantity))),
        ]);

        return $saved;
    }

    /** S-a încărcat: marfa culeasă iese din depozit. */
    public function load(int $id): Pick
    {
        $pick = $this->get($id)->load($this->clock->now());
        foreach ($pick->lines as $line) {
            if (($line->picked ?? 0.0) > 0) {
                $this->move(MoveKind::Dispatch, $line, Location::DISPATCH, null, $pick);
            }
        }
        $saved = $this->picks->save($pick);
        $this->history->record(Action::PickLoaded, $pick->orderNumber, ['client' => $pick->client]);

        return $saved;
    }

    private function move(MoveKind $kind, PickLine $line, string $from, ?string $to, Pick $pick): void
    {
        $this->warehouse->record(new StockMove($this->clock->now(), $kind, $line->sku, $line->name, $line->unit, (float) $line->picked, $from, $to, $pick->orderNumber, $this->user->actor()->name));
    }

    private function get(int $id): Pick
    {
        return $this->picks->find($id) ?? throw new InvalidStockMove("Nu există lista de culegere {$id}.");
    }
}
