<?php

namespace Tms\Shipping;

use DateTimeImmutable;

/**
 * O expediere: coletele unei comenzi trimise printr-un transportator. Se naște din
 * planul confirmat („De expediat”), primește AWB-ul și apoi trece prin stări numai
 * pe drumurile permise (ShipmentStatus::next). Fiecare schimbare dă o expediere nouă.
 */
final readonly class Shipment
{
    /** AWB: litere, cifre și liniuță, ca la transportatorii din România. */
    private const AWB = '/^[A-Za-z0-9][A-Za-z0-9-]{3,39}$/';

    public function __construct(
        public ?int $id,
        public string $orderNumber,
        public string $planDate,
        public string $carrierId,
        public ShipmentStatus $status,
        public ?string $awb,
        public int $parcels,
        public DateTimeImmutable $createdAt,
        public DateTimeImmutable $updatedAt,
        public ?string $trackingUrl = null,
        public ?string $externalRef = null,
    ) {
    }

    /** O expediere nouă, din planul confirmat al zilei $planDate (Y-m-d). */
    public static function ready(string $orderNumber, string $planDate, string $carrierId, int $parcels, DateTimeImmutable $at): self
    {
        return new self(null, $orderNumber, $planDate, $carrierId, ShipmentStatus::Ready, null, $parcels, $at, $at);
    }

    /** AWB-ul primit de la transportator (scris de mână sau dat de integrare). */
    public function book(string $awb, DateTimeImmutable $at): self
    {
        $awb = strtoupper(trim($awb));
        if ($this->status !== ShipmentStatus::Ready) {
            throw new InvalidTransition("Expedierea e „{$this->status->title()}”: AWB-ul se pune doar când e „De expediat”.");
        }
        if (! preg_match(self::AWB, $awb)) {
            throw new InvalidTransition('AWB-ul are 4–40 de litere, cifre sau liniuțe.');
        }

        return $this->with(ShipmentStatus::Booked, $awb, $this->carrierId, $this->parcels, $at);
    }

    /** Trece în starea dată, dacă drumul e permis. Înapoi la „De expediat” înseamnă AWB anulat. */
    public function moveTo(ShipmentStatus $to, DateTimeImmutable $at): self
    {
        if ($to === ShipmentStatus::Booked) {
            throw new InvalidTransition('„AWB generat” se pune odată cu AWB-ul.');
        }
        if (! $this->status->canMoveTo($to)) {
            throw new InvalidTransition("Din „{$this->status->title()}” nu se poate trece în „{$to->title()}”.");
        }

        $shipment = $this->with($to, $to === ShipmentStatus::Ready ? null : $this->awb, $this->carrierId, $this->parcels, $at);

        return $to === ShipmentStatus::Ready ? $shipment->linked(null, null) : $shipment; // AWB anulat: și legătura lui
    }

    /** Ce a mai dat transportatorul odată cu AWB-ul: pagina de urmărire și referința lui. */
    public function linked(?string $trackingUrl, ?string $externalRef): self
    {
        return new self($this->id, $this->orderNumber, $this->planDate, $this->carrierId, $this->status, $this->awb, $this->parcels, $this->createdAt, $this->updatedAt, $trackingUrl, $externalRef);
    }

    /** Planul s-a schimbat înainte de AWB: alt transportator sau alte colete. */
    public function replan(string $carrierId, int $parcels, DateTimeImmutable $at): self
    {
        if ($this->status !== ShipmentStatus::Ready) {
            throw new InvalidTransition('Cu AWB generat, transportatorul nu se mai schimbă din plan.');
        }

        return $this->with($this->status, $this->awb, $carrierId, $parcels, $at);
    }

    private function with(ShipmentStatus $status, ?string $awb, string $carrierId, int $parcels, DateTimeImmutable $at): self
    {
        return new self($this->id, $this->orderNumber, $this->planDate, $carrierId, $status, $awb, $parcels, $this->createdAt, $at, $this->trackingUrl, $this->externalRef);
    }
}
