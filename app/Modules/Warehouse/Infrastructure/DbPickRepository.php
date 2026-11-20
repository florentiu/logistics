<?php

namespace App\Modules\Warehouse\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use LogicException;
use Tms\Warehouse\Pick;
use Tms\Warehouse\PickLine;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;

/** Listele de culegere (picks) și rândurile lor (pick_lines), în baza firmei. */
final class DbPickRepository implements PickRepository
{
    private const AT = 'Y-m-d H:i:s';

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function find(int $id): ?Pick
    {
        return $this->hydrate($this->db->table('picks')->where('id', $id)->get()->all())[0] ?? null;
    }

    public function forOrder(string $orderNumber): ?Pick
    {
        return $this->hydrate($this->db->table('picks')->where('order_number', $orderNumber)->get()->all())[0] ?? null;
    }

    public function forOrders(array $orderNumbers): array
    {
        $found = [];
        foreach (array_chunk(array_values(array_unique($orderNumbers)), 500) as $chunk) {
            foreach ($this->hydrate($this->db->table('picks')->whereIn('order_number', $chunk)->get()->all()) as $pick) {
                $found[$pick->orderNumber] = $pick;
            }
        }

        return $found;
    }

    public function withStatus(PickStatus $status): array
    {
        $since = match ($status) {
            PickStatus::Open   => 'created_at',
            PickStatus::Picked => 'picked_at',
            PickStatus::Loaded => 'loaded_at',
        };

        return $this->hydrate($this->db->table('picks')->where('status', $status->value)->orderBy($since)->orderBy('id')->get()->all());
    }

    public function reserved(): array
    {
        $rows = $this->db->table('pick_lines')
            ->join('picks', 'picks.id', '=', 'pick_lines.pick_id')
            ->where('picks.status', PickStatus::Open->value)
            ->whereNotNull('pick_lines.location')
            ->groupBy('pick_lines.location', 'pick_lines.sku')
            ->selectRaw('pick_lines.location, pick_lines.sku, SUM(pick_lines.quantity) AS quantity')
            ->get();

        $reserved = [];
        foreach ($rows as $row) {
            $reserved["{$row->location}|{$row->sku}"] = (float) $row->quantity;
        }

        return $reserved;
    }

    public function save(Pick $pick): Pick
    {
        return $this->db->transaction(function () use ($pick) {
            $row = [
                'order_number' => $pick->orderNumber,
                'client'       => $pick->client,
                'status'       => $pick->status->value,
                'created_at'   => $pick->createdAt->format(self::AT),
                'picked_at'    => $pick->pickedAt?->format(self::AT),
                'loaded_at'    => $pick->loadedAt?->format(self::AT),
                'picker'       => $pick->picker,
            ];
            $id = $pick->id;
            if ($id === null) {
                $id = (int) $this->db->table('picks')->insertGetId($row);
            } else {
                $this->db->table('picks')->where('id', $id)->update($row);
                $this->db->table('pick_lines')->where('pick_id', $id)->delete();
            }
            $this->db->table('pick_lines')->insert(array_map(static fn (PickLine $l, int $i) => [
                'pick_id'  => $id,
                'position' => $i + 1,
                'sku'      => $l->sku,
                'name'     => $l->name,
                'unit'     => $l->unit,
                'quantity' => $l->quantity,
                'location' => $l->location,
                'picked'   => $l->picked,
            ], $pick->lines, array_keys($pick->lines)));

            return $this->find($id) ?? throw new LogicException("Lista de culegere {$id} nu s-a salvat.");
        });
    }

    /**
     * @param list<object> $rows rânduri din picks
     *
     * @return list<Pick>
     */
    private function hydrate(array $rows): array
    {
        if ($rows === []) {
            return [];
        }
        $lines = [];
        foreach ($this->db->table('pick_lines')->whereIn('pick_id', array_map(static fn (object $r) => $r->id, $rows))->orderBy('position')->get() as $l) {
            $lines[(int) $l->pick_id][] = new PickLine((string) $l->sku, (string) $l->name, (string) $l->unit, (float) $l->quantity, $l->location !== null ? (string) $l->location : null, $l->picked !== null ? (float) $l->picked : null);
        }
        $at = static fn (mixed $v): ?DateTimeImmutable => $v !== null ? new DateTimeImmutable((string) $v) : null;

        return array_values(array_filter(array_map(static function (object $r) use ($lines, $at): ?Pick {
            $status = PickStatus::tryFrom((string) $r->status);

            return $status === null ? null : new Pick(
                (int) $r->id, (string) $r->order_number, (string) $r->client, $status, $lines[(int) $r->id] ?? [],
                new DateTimeImmutable((string) $r->created_at), $at($r->picked_at), $at($r->loaded_at), (string) $r->picker,
            );
        }, $rows)));
    }
}
