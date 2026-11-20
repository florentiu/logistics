<?php

namespace Tests\Support\InMemory;

use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentEvent;
use Tms\Shipping\ShipmentRepository;
use Tms\Shipping\ShipmentStatus;

final class InMemoryShipments implements ShipmentRepository
{
    /** @var array<int, Shipment> */
    private array $shipments = [];

    /** @var array<int, list<ShipmentEvent>> */
    private array $events = [];

    public function find(int $id): ?Shipment
    {
        return $this->shipments[$id] ?? null;
    }

    public function activeFor(array $orderNumbers): array
    {
        $found = [];
        foreach ($this->shipments as $shipment) {
            if ($shipment->status !== ShipmentStatus::Cancelled && in_array($shipment->orderNumber, $orderNumbers, true)) {
                $found[$shipment->orderNumber] = $shipment;
            }
        }

        return $found;
    }

    public function findByAwb(string $awb): ?Shipment
    {
        foreach ($this->shipments as $shipment) {
            if ($shipment->awb === $awb) {
                return $shipment;
            }
        }

        return null;
    }

    public function inProgress(): array
    {
        return array_values(array_filter($this->shipments, static fn (Shipment $s) => $s->awb !== null && ! $s->status->isFinal()));
    }

    public function save(Shipment $shipment): Shipment
    {
        $id    = $shipment->id ?? count($this->shipments) + 1;
        $saved = new Shipment($id, $shipment->orderNumber, $shipment->planDate, $shipment->carrierId, $shipment->status, $shipment->awb, $shipment->parcels, $shipment->createdAt, $shipment->updatedAt, $shipment->trackingUrl, $shipment->externalRef);

        return $this->shipments[$id] = $saved;
    }

    public function addEvent(int $shipmentId, ShipmentEvent $event): void
    {
        $this->events[$shipmentId][] = $event;
    }

    public function events(int $shipmentId): array
    {
        return $this->events[$shipmentId] ?? [];
    }

    public function counts(): array
    {
        return array_count_values(array_map(static fn (Shipment $s) => $s->status->value, $this->shipments));
    }

    /** @return list<Shipment> toate, în ordinea în care au apărut */
    public function all(): array
    {
        return array_values($this->shipments);
    }
}
