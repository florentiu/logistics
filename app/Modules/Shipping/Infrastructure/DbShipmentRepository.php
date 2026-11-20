<?php

namespace App\Modules\Shipping\Infrastructure;

use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentEvent;
use Tms\Shipping\ShipmentRepository;
use Tms\Shipping\ShipmentStatus;

/** Expedierile (shipments) și pașii lor (shipment_events), în baza firmei. */
final class DbShipmentRepository implements ShipmentRepository
{
    private const AT = 'Y-m-d H:i:s';

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function find(int $id): ?Shipment
    {
        $row = $this->db->table('shipments')->where('id', $id)->first();

        return $row !== null ? self::fromRow($row) : null;
    }

    public function activeFor(array $orderNumbers): array
    {
        $found = [];
        $rows  = $this->db->table('shipments')->whereIn('order_number', $orderNumbers)->where('status', '!=', ShipmentStatus::Cancelled->value)->orderBy('id')->get();
        foreach ($rows as $row) {
            $shipment = self::fromRow($row);
            if ($shipment !== null) {
                $found[$shipment->orderNumber] = $shipment;
            }
        }

        return $found;
    }

    public function findByAwb(string $awb): ?Shipment
    {
        $row = $this->db->table('shipments')->where('awb', $awb)->orderByDesc('id')->first();

        return $row !== null ? self::fromRow($row) : null;
    }

    public function inProgress(): array
    {
        $final = array_map(static fn (ShipmentStatus $s) => $s->value, array_filter(ShipmentStatus::cases(), static fn (ShipmentStatus $s) => $s->isFinal()));
        $rows  = $this->db->table('shipments')->whereNotNull('awb')->whereNotIn('status', $final)->orderBy('id')->get();

        return array_values(array_filter(array_map(self::fromRow(...), $rows->all())));
    }

    public function save(Shipment $shipment): Shipment
    {
        $row = [
            'order_number' => $shipment->orderNumber,
            'plan_date'    => $shipment->planDate,
            'carrier_id'   => $shipment->carrierId,
            'status'       => $shipment->status->value,
            'awb'          => $shipment->awb,
            'parcels'      => $shipment->parcels,
            'created_at'   => $shipment->createdAt->format(self::AT),
            'updated_at'   => $shipment->updatedAt->format(self::AT),
            'tracking_url' => $shipment->trackingUrl,
            'external_ref' => $shipment->externalRef,
        ];
        if ($shipment->id === null) {
            $id = (int) $this->db->table('shipments')->insertGetId($row);
        } else {
            $id = $shipment->id;
            $this->db->table('shipments')->where('id', $id)->update($row);
        }

        return new Shipment($id, $shipment->orderNumber, $shipment->planDate, $shipment->carrierId, $shipment->status, $shipment->awb, $shipment->parcels, $shipment->createdAt, $shipment->updatedAt, $shipment->trackingUrl, $shipment->externalRef);
    }

    public function addEvent(int $shipmentId, ShipmentEvent $event): void
    {
        $this->db->table('shipment_events')->insert([
            'shipment_id' => $shipmentId,
            'at'          => $event->at->format(self::AT),
            'status'      => $event->status->value,
            'note'        => mb_substr($event->note, 0, 255),
            'source'      => $event->source,
        ]);
    }

    public function events(int $shipmentId): array
    {
        $events = [];
        foreach ($this->db->table('shipment_events')->where('shipment_id', $shipmentId)->orderBy('id')->get() as $row) {
            $status = ShipmentStatus::tryFrom((string) $row->status);
            if ($status !== null) {
                $events[] = new ShipmentEvent(new DateTimeImmutable((string) $row->at), $status, (string) $row->note, (string) $row->source);
            }
        }

        return $events;
    }

    public function counts(): array
    {
        return array_map('intval', $this->db->table('shipments')->selectRaw('status, COUNT(*) AS n')->groupBy('status')->pluck('n', 'status')->all());
    }

    private static function fromRow(object $row): ?Shipment
    {
        $status = ShipmentStatus::tryFrom((string) $row->status);

        return $status === null ? null : new Shipment(
            (int) $row->id,
            (string) $row->order_number,
            substr((string) $row->plan_date, 0, 10),
            (string) $row->carrier_id,
            $status,
            $row->awb !== null ? (string) $row->awb : null,
            (int) $row->parcels,
            new DateTimeImmutable((string) $row->created_at),
            new DateTimeImmutable((string) $row->updated_at),
            isset($row->tracking_url) ? (string) $row->tracking_url : null,
            isset($row->external_ref) ? (string) $row->external_ref : null,
        );
    }
}
