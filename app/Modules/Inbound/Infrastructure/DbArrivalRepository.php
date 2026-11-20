<?php

namespace App\Modules\Inbound\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Illuminate\Database\Query\Builder;
use LogicException;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\ArrivalStatus;

/** Sosirile (arrivals) și produsele lor (arrival_lines), în baza firmei. */
final class DbArrivalRepository implements ArrivalRepository
{
    private const AT = 'Y-m-d H:i:s';

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function find(int $id): ?Arrival
    {
        return $this->hydrate($this->db->table('arrivals')->where('id', $id)->get()->all())[0] ?? null;
    }

    public function findByNumber(string $number): ?Arrival
    {
        return $this->hydrate($this->db->table('arrivals')->where('number', $number)->get()->all())[0] ?? null;
    }

    public function ofDay(string $date): array
    {
        return $this->hydrate($this->db->table('arrivals')
            ->where('expected_at', '>=', "{$date} 00:00:00")->where('expected_at', '<=', "{$date} 23:59:59")
            ->orderBy('expected_at')->orderBy('id')->get()->all());
    }

    public function unloadingAt(int $dock): ?Arrival
    {
        return $this->hydrate($this->db->table('arrivals')->where('dock', $dock)->where('status', ArrivalStatus::Unloading->value)->get()->all())[0] ?? null;
    }

    public function withOpenIssues(): array
    {
        return $this->hydrate($this->db->table('arrivals')
            ->whereIn('status', [ArrivalStatus::Received->value, ArrivalStatus::Departed->value])
            ->whereNull('resolved_at')
            ->whereExists(static fn (Builder $q) => $q->from('arrival_lines')->whereColumn('arrival_lines.arrival_id', 'arrivals.id')
                ->where(static fn (Builder $l) => $l->whereColumn('arrival_lines.received', '!=', 'arrival_lines.expected')->orWhere('arrival_lines.damaged', '>', 0)))
            ->orderBy('received_at')->orderBy('id')
            ->get()->all());
    }

    public function save(Arrival $arrival): Arrival
    {
        return $this->db->transaction(function () use ($arrival) {
            $row = [
                'number'       => $arrival->number,
                'supplier'     => $arrival->supplier,
                'supplier_cui' => $arrival->supplierCui,
                'expected_at'  => $arrival->expectedAt->format(self::AT),
                'slot_minutes' => $arrival->slotMinutes,
                'dock'         => $arrival->dock,
                'plate'        => $arrival->plate,
                'status'       => $arrival->status->value,
                'announced_at' => $arrival->announcedAt->format(self::AT),
                'arrived_at'   => $arrival->arrivedAt?->format(self::AT),
                'docked_at'    => $arrival->dockedAt?->format(self::AT),
                'received_at'  => $arrival->receivedAt?->format(self::AT),
                'departed_at'  => $arrival->departedAt?->format(self::AT),
                'resolved_at'  => $arrival->resolvedAt?->format(self::AT),
                'resolution'   => $arrival->resolution,
            ];
            $id = $arrival->id;
            if ($id === null) {
                $id = (int) $this->db->table('arrivals')->insertGetId($row);
            } else {
                $this->db->table('arrivals')->where('id', $id)->update($row);
                $this->db->table('arrival_lines')->where('arrival_id', $id)->delete();
            }
            $this->db->table('arrival_lines')->insert(array_map(static fn (ArrivalLine $l, int $i) => [
                'arrival_id' => $id,
                'position'   => $i + 1,
                'code'       => $l->code,
                'name'       => $l->name,
                'unit'       => $l->unit,
                'expected'   => $l->expected,
                'received'   => $l->received,
                'damaged'    => $l->damaged,
            ], $arrival->lines, array_keys($arrival->lines)));

            return $this->find($id) ?? throw new LogicException("Sosirea {$id} nu s-a salvat.");
        });
    }

    /**
     * @param list<object> $rows rânduri din arrivals
     *
     * @return list<Arrival>
     */
    private function hydrate(array $rows): array
    {
        if ($rows === []) {
            return [];
        }
        $lines = [];
        foreach ($this->db->table('arrival_lines')->whereIn('arrival_id', array_map(static fn (object $r) => $r->id, $rows))->orderBy('position')->get() as $line) {
            $lines[(int) $line->arrival_id][] = new ArrivalLine(
                (string) $line->code,
                (string) $line->name,
                (string) $line->unit,
                (float) $line->expected,
                $line->received !== null ? (float) $line->received : null,
                (float) $line->damaged,
            );
        }
        $at = static fn (mixed $v): ?DateTimeImmutable => $v !== null ? new DateTimeImmutable((string) $v) : null;

        return array_values(array_filter(array_map(static function (object $r) use ($lines, $at): ?Arrival {
            $status = ArrivalStatus::tryFrom((string) $r->status);
            if ($status === null) {
                return null; // o stare necunoscută (date vechi): lăsată deoparte
            }

            return new Arrival(
                id: (int) $r->id,
                number: (string) $r->number,
                supplier: (string) $r->supplier,
                supplierCui: $r->supplier_cui !== null ? (string) $r->supplier_cui : null,
                expectedAt: new DateTimeImmutable((string) $r->expected_at),
                slotMinutes: (int) $r->slot_minutes,
                dock: $r->dock !== null ? (int) $r->dock : null,
                plate: $r->plate !== null ? (string) $r->plate : null,
                lines: $lines[(int) $r->id] ?? [],
                status: $status,
                announcedAt: new DateTimeImmutable((string) $r->announced_at),
                arrivedAt: $at($r->arrived_at),
                dockedAt: $at($r->docked_at),
                receivedAt: $at($r->received_at),
                departedAt: $at($r->departed_at),
                resolvedAt: $at($r->resolved_at),
                resolution: (string) $r->resolution,
            );
        }, $rows)));
    }
}
