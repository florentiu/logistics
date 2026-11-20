<?php

namespace Tms\Warehouse;

use Tms\History\Action;
use Tms\History\History;
use Tms\Inbound\Arrival;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;

/**
 * Stocul depozitului: marfa recepționată intră în zona de recepție, de acolo se
 * depozitează pe rafturi (cu o locație sugerată), iar rafturile se pot bloca. Fiecare
 * mișcare intră în registrul de stoc; depozitarea și blocările, și în istoric.
 */
final readonly class WarehouseService
{
    /** Cât se rotunjesc cantitățile (3 zecimale, ca în tabele). */
    private const EPSILON = 0.0005;

    public function __construct(
        private WarehouseRepository $warehouse,
        private History $history,
        private Clock $clock,
        private CurrentUser $user,
    ) {
    }

    /**
     * Recepția unei sosiri: marfa bună (primită, fără cea deteriorată) intră în zona de
     * recepție. Un produs al unui aviz intră o singură dată, oricâte ori s-ar cere.
     *
     * @return int câte produse au intrat
     */
    public function receive(Arrival $arrival): int
    {
        $count = 0;
        foreach ($arrival->lines as $line) {
            $good = ($line->received ?? 0.0) - $line->damaged;
            if ($good <= 0 || $this->warehouse->hasReceipt($arrival->number, $line->code)) {
                continue;
            }
            $this->warehouse->record(new StockMove(
                $arrival->receivedAt ?? $this->clock->now(), MoveKind::Receipt, $line->code, $line->name, $line->unit, $good,
                null, Location::RECEIVING, $arrival->number, $this->user->actor()->name,
            ));
            $count++;
        }

        return $count;
    }

    /** @return list<StockItem> ce așteaptă în zona de recepție, cel mai vechi întâi */
    public function waiting(): array
    {
        $items = $this->warehouse->stockAt(Location::RECEIVING);
        usort($items, static fn (StockItem $a, StockItem $b) => $a->since <=> $b->since);

        return $items;
    }

    /**
     * Unde să pună un produs: pe un raft unde e deja (neblocat) sau, altfel, pe primul
     * raft gol și neblocat. Null dacă nu e niciun loc.
     */
    public function suggest(string $productCode): ?Location
    {
        foreach ($this->warehouse->stockOf($productCode) as $item) {
            $location = $this->warehouse->location($item->location);
            if ($location !== null && $location->isRack() && ! $location->isBlocked()) {
                return $location;
            }
        }
        $occupied = array_flip(array_map(static fn (StockItem $i) => $i->location, $this->warehouse->stock()));
        foreach ($this->warehouse->locations() as $location) {
            if ($location->isRack() && ! $location->isBlocked() && ! isset($occupied[$location->code])) {
                return $location;
            }
        }

        return null;
    }

    /** Mută din zona de recepție pe raftul $to cantitatea dată dintr-un produs. */
    public function putaway(string $productCode, float $quantity, string $to): StockMove
    {
        $target = $this->warehouse->location($to) ?? throw new InvalidStockMove("Nu există locația {$to}.");
        if (! $target->isRack()) {
            throw new InvalidStockMove('Alege un raft, nu zona de ' . mb_strtolower($target->title()) . '.');
        }
        if ($target->isBlocked()) {
            throw new InvalidStockMove("Locația {$target->code} e blocată: {$target->blockedReason}.");
        }
        $item = array_find($this->warehouse->stockAt(Location::RECEIVING), static fn (StockItem $i) => $i->productCode === $productCode)
            ?? throw new InvalidStockMove("Produsul {$productCode} nu e în zona de recepție.");
        if ($quantity <= 0 || $quantity > $item->quantity + self::EPSILON) {
            throw new InvalidStockMove("Din {$item->productName} poți depozita cel mult {$item->quantity} {$item->unit}.");
        }

        $move = new StockMove($this->clock->now(), MoveKind::Putaway, $item->productCode, $item->productName, $item->unit, $quantity, Location::RECEIVING, $target->code, '', $this->user->actor()->name);
        $this->warehouse->record($move);
        $this->history->record(Action::StockPutaway, $item->productCode, ['name' => $item->productName, 'quantity' => $quantity, 'unit' => $item->unit, 'to' => $target->code]);

        return $move;
    }

    public function block(string $code, string $reason): Location
    {
        $location = $this->get($code)->block($reason);
        $this->warehouse->saveLocation($location);
        $this->history->record(Action::LocationBlocked, $location->code, ['reason' => $location->blockedReason]);

        return $location;
    }

    public function unblock(string $code): Location
    {
        $location = $this->get($code);
        if (! $location->isBlocked()) {
            throw new InvalidStockMove("Locația {$code} nu e blocată.");
        }
        $this->warehouse->saveLocation($location->unblock());
        $this->history->record(Action::LocationUnblocked, $location->code, ['reason' => $location->blockedReason]);

        return $location->unblock();
    }

    private function get(string $code): Location
    {
        return $this->warehouse->location($code) ?? throw new InvalidStockMove("Nu există locația {$code}.");
    }
}
