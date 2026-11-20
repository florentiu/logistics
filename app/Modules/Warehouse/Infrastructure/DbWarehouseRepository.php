<?php

namespace App\Modules\Warehouse\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Illuminate\Database\Query\Builder;
use Tms\Warehouse\Location;
use Tms\Warehouse\MoveKind;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\StockMove;
use Tms\Warehouse\WarehouseRepository;

/** Locațiile (locations), stocul pe locații (stock) și registrul mișcărilor (stock_moves), în baza firmei. */
final class DbWarehouseRepository implements WarehouseRepository
{
    private const AT = 'Y-m-d H:i:s';

    /** Sub cât o cantitate e zero (3 zecimale, ca în tabele). */
    private const EPSILON = 0.0005;

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function locations(): array
    {
        return array_map(self::toLocation(...), $this->db->table('locations')
            ->orderByRaw('CASE WHEN code IN (?, ?) THEN 1 ELSE 0 END', [Location::RECEIVING, Location::DISPATCH])
            ->orderBy('rack_row')->orderBy('rack_column')->orderBy('rack_level')
            ->get()->all());
    }

    public function location(string $code): ?Location
    {
        $row = $this->db->table('locations')->where('code', $code)->first();

        return $row !== null ? self::toLocation($row) : null;
    }

    public function saveLocation(Location $location): void
    {
        $this->db->table('locations')->updateOrInsert(['code' => $location->code], [
            'rack_row'       => $location->row,
            'rack_column'    => $location->column,
            'rack_level'     => $location->level,
            'blocked_reason' => $location->blockedReason,
        ]);
    }

    public function stock(): array
    {
        return $this->items($this->db->table('stock')->orderBy('product_code')->orderBy('location'));
    }

    public function stockAt(string $location): array
    {
        return $this->items($this->db->table('stock')->where('location', $location)->orderBy('product_code'));
    }

    public function stockOf(string $productCode): array
    {
        return $this->items($this->db->table('stock')->where('product_code', $productCode)->orderBy('since')->orderBy('location'));
    }

    public function record(StockMove $move): void
    {
        $this->db->transaction(function () use ($move) {
            if ($move->from !== null) {
                $this->change($move->from, $move, -$move->quantity);
            }
            if ($move->to !== null) {
                $this->change($move->to, $move, $move->quantity);
            }
            $this->db->table('stock_moves')->insert([
                'at'            => $move->at->format(self::AT),
                'kind'          => $move->kind->value,
                'product_code'  => $move->productCode,
                'product_name'  => $move->productName,
                'unit'          => $move->unit,
                'quantity'      => $move->quantity,
                'from_location' => $move->from,
                'to_location'   => $move->to,
                'reference'     => $move->reference,
                'user_name'     => $move->userName,
            ]);
        });
    }

    public function hasReceipt(string $reference, string $productCode): bool
    {
        return $this->db->table('stock_moves')->where('kind', MoveKind::Receipt->value)->where('reference', $reference)->where('product_code', $productCode)->exists();
    }

    public function receiptsBetween(DateTimeImmutable $from, DateTimeImmutable $to): array
    {
        return $this->moves($this->db->table('stock_moves')->where('kind', MoveKind::Receipt->value)
            ->where('at', '>', $from->format(self::AT))->where('at', '<=', $to->format(self::AT))
            ->orderBy('at')->orderBy('id'));
    }

    public function movesOn(DateTimeImmutable $day): array
    {
        return $this->moves($this->db->table('stock_moves')
            ->where('at', '>=', $day->format('Y-m-d 00:00:00'))->where('at', '<=', $day->format('Y-m-d 23:59:59'))
            ->orderByDesc('at')->orderByDesc('id'));
    }

    /** @return list<StockMove> */
    private function moves(Builder $query): array
    {
        return array_values(array_filter(array_map(static function (object $r): ?StockMove {
            $kind = MoveKind::tryFrom((string) $r->kind);

            return $kind === null ? null : new StockMove(
                new DateTimeImmutable((string) $r->at), $kind, (string) $r->product_code, (string) $r->product_name, (string) $r->unit,
                (float) $r->quantity, $r->from_location !== null ? (string) $r->from_location : null, $r->to_location !== null ? (string) $r->to_location : null,
                (string) $r->reference, (string) $r->user_name,
            );
        }, $query->get()->all())));
    }

    /** Schimbă cât e dintr-un produs într-o locație; ce ajunge la zero dispare din stoc. */
    private function change(string $location, StockMove $move, float $delta): void
    {
        $row = $this->db->table('stock')->where('location', $location)->where('product_code', $move->productCode)->lockForUpdate()->first();
        $qty = ($row !== null ? (float) $row->quantity : 0.0) + $delta;

        if ($qty <= self::EPSILON) {
            $this->db->table('stock')->where('location', $location)->where('product_code', $move->productCode)->delete();

            return;
        }
        $this->db->table('stock')->updateOrInsert(
            ['location' => $location, 'product_code' => $move->productCode],
            ['product_name' => $move->productName, 'unit' => $move->unit, 'quantity' => round($qty, 3), 'since' => $move->at->format(self::AT)],
        );
    }

    /** @return list<StockItem> */
    private function items(Builder $query): array
    {
        return array_map(static fn (object $r) => new StockItem(
            (string) $r->location, (string) $r->product_code, (string) $r->product_name, (string) $r->unit, (float) $r->quantity, new DateTimeImmutable((string) $r->since),
        ), $query->get()->all());
    }

    private static function toLocation(object $row): Location
    {
        return new Location((string) $row->code, (string) $row->rack_row, (int) $row->rack_column, (int) $row->rack_level, $row->blocked_reason !== null ? (string) $row->blocked_reason : null);
    }
}
