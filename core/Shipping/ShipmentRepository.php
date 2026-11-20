<?php

namespace Tms\Shipping;

/** Expedierile și pașii lor. Ce nu se mai poate citi (o stare veche) se lasă deoparte. */
interface ShipmentRepository
{
    public function find(int $id): ?Shipment;

    /**
     * Expedierile care nu sunt anulate ale comenzilor date (cel mult una pe comandă).
     *
     * @param list<string> $orderNumbers
     *
     * @return array<string, Shipment> nr. comandă → expediere
     */
    public function activeFor(array $orderNumbers): array;

    public function findByAwb(string $awb): ?Shipment;

    /** @return list<Shipment> cele cu AWB care nu au ajuns într-o stare finală (de urmărit) */
    public function inProgress(): array;

    /** Salvează și o întoarce cu id (una nouă îl primește acum). */
    public function save(Shipment $shipment): Shipment;

    public function addEvent(int $shipmentId, ShipmentEvent $event): void;

    /** @return list<ShipmentEvent> de la primul la ultimul */
    public function events(int $shipmentId): array;

    /** @return array<string, int> stare → câte expedieri */
    public function counts(): array;
}
