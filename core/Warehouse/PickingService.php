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
 * altor liste); ce nu ajunge rămâne „lipsă stoc”, până când marfa intră și lista se
 * completează (refill). Culegerea mută marfa de pe raft în zona de expediere, încărcarea
 * o scoate din depozit. Totul prin registrul de stoc; culegerea, completarea și
 * încărcarea, și în istoric.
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
        $done   = $this->picks->forOrders(array_map(static fn (Order $o) => $o->number, $orders));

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
            array_push($lines, ...$this->allocate($product['sku'], $product['name'], '', $product['quantity'], $reserved));
        }

        return $this->picks->save(Pick::prepare($order->number, $order->client, $lines, $this->clock->now()));
    }

    /**
     * Caută din nou în stoc ce lipsește dintr-o listă de cules (marfa a intrat între
     * timp): rândurile fără raft primesc rafturi, cât se găsește, după aceleași reguli ca
     * la listă. Ce rămâne fără stoc rămâne lipsă.
     */
    public function refill(int $id): Pick
    {
        $pick = $this->get($id);
        if ($pick->status !== PickStatus::Open) {
            throw new InvalidStockMove("Comanda {$pick->orderNumber} e „{$pick->status->title()}”: nu se mai completează.");
        }
        if (! array_any($pick->lines, static fn (PickLine $l) => $l->isMissing())) {
            throw new InvalidStockMove("Comanda {$pick->orderNumber} nu are lipsuri.");
        }
        $reserved = $this->picks->reserved();
        $lines    = $this->filled($pick, $reserved);
        $found    = self::located($lines) - self::located($pick->lines);
        if ($found <= self::EPSILON) {
            throw new InvalidStockMove('Încă nu e stoc liber pentru: ' . implode(', ', self::missing($pick->lines)) . '.');
        }

        $saved = $this->picks->save($pick->refilled($lines));
        $this->history->record(Action::PickRefilled, $pick->orderNumber, ['missing' => self::missing($saved->lines)]);

        return $saved;
    }

    /** @return int câte liste cu lipsuri s-au completat (măcar în parte), cele mai vechi întâi */
    public function refillAll(): int
    {
        $refilled = 0;
        foreach ($this->refillable() as $pick) {
            try {
                $this->refill((int) $pick->id);
                $refilled++;
            } catch (InvalidStockMove) {
                // stocul liber s-a dus la o listă mai veche
            }
        }

        return $refilled;
    }

    /**
     * Listele de cules cu lipsuri pentru care e acum stoc liber (măcar o parte), cele mai
     * vechi întâi: fiecare ia din ce rămâne după cele dinaintea ei.
     *
     * @return list<Pick>
     */
    public function refillable(): array
    {
        $reserved = $this->picks->reserved();
        $found    = [];
        foreach ($this->picks->withStatus(PickStatus::Open) as $pick) {
            if (array_any($pick->lines, static fn (PickLine $l) => $l->isMissing())
                && self::located($this->filled($pick, $reserved)) - self::located($pick->lines) > self::EPSILON) {
                $found[] = $pick;
            }
        }

        return $found;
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

    /**
     * De pe ce rafturi se ia o cantitate dintr-un produs: întâi stocul cel mai vechi, fără
     * rafturile blocate și fără ce e promis deja ($reserved, actualizat aici). Ce nu
     * ajunge e un rând fără raft (lipsă).
     *
     * @param array<string, float> $reserved „cod raft|SKU” → cantitate promisă
     *
     * @return list<PickLine>
     */
    private function allocate(string $sku, string $name, string $unit, float $need, array &$reserved): array
    {
        $stock = $this->warehouse->stockOf($sku);
        $unit  = $stock[0]->unit ?? $unit;
        $lines = [];
        foreach ($stock as $item) {
            if ($need <= self::EPSILON) {
                break;
            }
            $location = $this->warehouse->location($item->location);
            $key      = "{$item->location}|{$item->productCode}";
            $free     = $item->quantity - ($reserved[$key] ?? 0.0);
            if ($location === null || ! $location->isRack() || $location->isBlocked() || $free <= self::EPSILON) {
                continue;
            }
            $take           = min($need, $free);
            $lines[]        = new PickLine($sku, $name, $unit, round($take, 3), $item->location);
            $reserved[$key] = ($reserved[$key] ?? 0.0) + $take;
            $need          -= $take;
        }
        if ($need > self::EPSILON) {
            $lines[] = new PickLine($sku, $name, $unit, round($need, 3), null); // fără stoc
        }

        return $lines;
    }

    /**
     * Rândurile listei cu lipsurile căutate din nou în stoc. Un raft găsit pentru un produs
     * care se ia deja de acolo se adună la rândul lui (ca și lipsurile aceluiași produs).
     *
     * @param array<string, float> $reserved „cod raft|SKU” → cantitate promisă (actualizat aici)
     *
     * @return list<PickLine>
     */
    private function filled(Pick $pick, array &$reserved): array
    {
        $lines = [];
        foreach ($pick->lines as $line) {
            foreach ($line->isMissing() ? $this->allocate($line->sku, $line->name, $line->unit, $line->quantity, $reserved) : [$line] as $new) {
                $same = array_find_key($lines, static fn (PickLine $l) => $l->sku === $new->sku && $l->location === $new->location);
                if ($same === null) {
                    $lines[] = $new;
                } else {
                    $lines[$same] = $lines[$same]->plus($new->quantity);
                }
            }
        }

        return $lines;
    }

    /** @param list<PickLine> $lines */
    private static function located(array $lines): float
    {
        return array_sum(array_map(static fn (PickLine $l) => $l->isMissing() ? 0.0 : $l->quantity, $lines));
    }

    /**
     * @param list<PickLine> $lines
     *
     * @return list<string> produsele care lipsesc
     */
    private static function missing(array $lines): array
    {
        return array_values(array_map(static fn (PickLine $l) => $l->name, array_filter($lines, static fn (PickLine $l) => $l->isMissing())));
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
