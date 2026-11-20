<?php

namespace Tms\Shipping;

use LogicException;
use Tms\History\Action;
use Tms\History\History;
use Tms\Orders\OrderRepository;
use Tms\Orders\Package;
use Tms\Planning\DayPlan;
use Tms\Planning\PlanObserver;
use Tms\Planning\PlannedOrder;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;
use Tms\Shipping\Gateway\Address;
use Tms\Shipping\Gateway\CarrierGateway;
use Tms\Shipping\Gateway\Gateways;
use Tms\Shipping\Gateway\LabelFile;
use Tms\Shipping\Gateway\ShipmentRequest;
use Tms\Shipping\Gateway\TrackingUpdate;
use Tms\Transport\Carrier;
use Tms\Transport\Carriers;
use Tms\Transport\Method;

/**
 * Expedierile: se nasc din planul confirmat (ca observator al planificării), primesc
 * AWB-ul (scris de mână sau de la integrarea transportatorului) și își schimbă starea
 * doar pe drumurile permise: de mână sau de la transportator (webhook, urmărire).
 * Fiecare pas intră în pașii expedierii și în istoricul firmei (cine, când).
 */
final readonly class ShippingService implements PlanObserver
{
    public function __construct(
        private ShipmentRepository $shipments,
        private History $history,
        private Clock $clock,
        private Gateways $gateways,
        private OrderRepository $orders,
        private SettingsStore $settings,
    ) {
    }

    /**
     * Planul zilei s-a confirmat: câte o expediere „De expediat” pentru fiecare comandă
     * trimisă printr-un transportator. Se poate confirma de mai multe ori: o comandă
     * nu primește a doua expediere, iar una fără AWB urmează planul (alt transportator,
     * sau anulată dacă a trecut pe flotă / neplanificată).
     */
    public function confirmed(DayPlan $day): void
    {
        $now      = $this->clock->now();
        $existing = $this->shipments->activeFor(array_map(static fn (PlannedOrder $o) => $o->order->number, $day->plan->orders));
        $created  = 0;

        foreach ($day->plan->orders as $planned) {
            $shipment = $existing[$planned->order->number] ?? null;
            $carrier  = $planned->is(Method::Curierat) ? $planned->carrier : null;
            $unbooked = $shipment !== null && $shipment->status === ShipmentStatus::Ready; // fără AWB: urmează planul

            if ($carrier !== null && $shipment === null) {
                $saved = $this->shipments->save(Shipment::ready($planned->order->number, $day->date, $carrier->id, $planned->order->parcels, $now));
                $this->event($saved, 'Din planul confirmat', ShipmentEvent::PLAN);
                $created++;
            } elseif ($carrier !== null && $unbooked && ($shipment->carrierId !== $carrier->id || $shipment->parcels !== $planned->order->parcels)) {
                $this->event($this->shipments->save($shipment->replan($carrier->id, $planned->order->parcels, $now)), "Planul s-a schimbat: {$carrier->name}", ShipmentEvent::PLAN);
            } elseif ($carrier === null && $unbooked) {
                $this->event($this->shipments->save($shipment->moveTo(ShipmentStatus::Cancelled, $now)), 'Nu mai pleacă prin curierat', ShipmentEvent::PLAN);
            }
        }

        if ($created > 0) {
            $this->history->record(Action::ShipmentsCreated, $day->date, ['count' => $created]);
        }
    }

    /** Transportatorul expedierii are integrare (AWB, etichetă și stări prin API)? */
    public function isAutomatic(Shipment $shipment): bool
    {
        return $this->gateways->isAutomatic($this->carrierOf($shipment));
    }

    /** AWB-ul unei expedieri „De expediat”, scris de mână. */
    public function book(int $id, string $awb): Shipment
    {
        $shipment = $this->get($id);
        if ($this->isAutomatic($shipment)) {
            throw new InvalidTransition("La {$this->carrierOf($shipment)->name}, AWB-ul îl generează integrarea: „Generează AWB”.");
        }

        $booked = $shipment->book($awb, $this->clock->now());

        return $this->booked($booked, "AWB {$booked->awb}", ShipmentEvent::MANUAL);
    }

    /** AWB-ul generat de integrarea transportatorului (Innoship …), cu pagina de urmărire. */
    public function generate(int $id): Shipment
    {
        $shipment = $this->get($id);
        $carrier  = $this->carrierOf($shipment);
        $gateway  = $this->gatewayOf($shipment);
        if ($shipment->status !== ShipmentStatus::Ready) {
            throw new InvalidTransition("Expedierea e „{$shipment->status->title()}”: AWB-ul se generează doar când e „De expediat”.");
        }

        $booking = $gateway->book($this->requestFor($shipment));
        $booked  = $shipment->book($booking->awb, $this->clock->now())->linked($booking->trackingUrl, $booking->externalRef);

        return $this->booked($booked, "AWB {$booked->awb} generat de {$carrier->name}", ShipmentEvent::CARRIER);
    }

    /** Eticheta de lipit pe colet (PDF), de la integrarea transportatorului. */
    public function label(int $id): LabelFile
    {
        $shipment = $this->get($id);
        if ($shipment->awb === null) {
            throw new InvalidTransition('Expedierea nu are AWB încă.');
        }

        return $this->gatewayOf($shipment)->label($shipment);
    }

    /**
     * Altă stare, dacă drumul e permis (altfel InvalidTransition). AWB anulat (înapoi la
     * „De expediat”) se anulează întâi și la transportator, dacă are integrare.
     */
    public function changeStatus(int $id, ShipmentStatus $to, string $note = '', string $source = ShipmentEvent::MANUAL): Shipment
    {
        $before = $this->get($id);
        $after  = $before->moveTo($to, $this->clock->now()); // întâi verificarea, apoi transportatorul
        if ($to === ShipmentStatus::Ready && $source === ShipmentEvent::MANUAL && $this->isAutomatic($before)) {
            $this->gatewayOf($before)->cancel($before);
        }

        $saved = $this->shipments->save($after);
        $note  = mb_substr(trim($note), 0, 200);
        $this->event($saved, $note, $source);
        $this->history->record(Action::ShipmentStatus, $saved->orderNumber, ['from' => $before->status->title(), 'to' => $to->title(), 'note' => $note]);

        return $saved;
    }

    /**
     * Întreabă transportatorii cu integrare unde au ajuns expedierile pe drum și
     * aplică ce s-a schimbat (verificarea periodică).
     *
     * @return int câte expedieri și-au schimbat starea
     */
    public function track(): int
    {
        $byCarrier = [];
        foreach ($this->shipments->inProgress() as $shipment) {
            $byCarrier[$shipment->carrierId][] = $shipment;
        }

        $changed = 0;
        foreach ($byCarrier as $carrierId => $shipments) {
            $gateway = $this->gateways->for($this->carriers()->get((string) $carrierId));
            if ($gateway !== null) {
                $changed += $this->apply($gateway->track($shipments));
            }
        }

        return $changed;
    }

    /**
     * Stările venite de la transportator (urmărire sau webhook). Ce nu e o schimbare
     * sau nu e un drum permis (de exemplu o stare veche, venită târziu) se lasă deoparte.
     *
     * @param list<TrackingUpdate> $updates
     *
     * @return int câte expedieri și-au schimbat starea
     */
    public function apply(array $updates): int
    {
        $changed = 0;
        foreach ($updates as $update) {
            $shipment = $this->shipments->findByAwb($update->awb);
            // „AWB generat” vine doar odată cu AWB-ul; o stare veche, venită târziu, nu e un drum permis
            if ($shipment === null || $shipment->id === null || $update->status === ShipmentStatus::Booked || ! $shipment->status->canMoveTo($update->status)) {
                continue;
            }
            $this->changeStatus($shipment->id, $update->status, $update->note, ShipmentEvent::CARRIER);
            $changed++;
        }

        return $changed;
    }

    /** @return array<string, int> stare → câte expedieri, pentru fiecare stare (în ordinea stărilor) */
    public function counts(): array
    {
        $counts = $this->shipments->counts();

        return array_combine(
            array_map(static fn (ShipmentStatus $s) => $s->value, ShipmentStatus::cases()),
            array_map(static fn (ShipmentStatus $s) => $counts[$s->value] ?? 0, ShipmentStatus::cases()),
        );
    }

    /** @return list<ShipmentEvent> */
    public function events(int $id): array
    {
        return $this->shipments->events($id);
    }

    /** Ce primește transportatorul: destinatarul din comandă, coletele ei și expeditorul din Setări. */
    private function requestFor(Shipment $shipment): ShipmentRequest
    {
        $order = $this->orders->find($shipment->orderNumber) ?? throw new InvalidTransition("Comanda {$shipment->orderNumber} nu mai există.");
        if ($order->phone === null) {
            throw new InvalidTransition("Comanda {$order->number} nu are telefon de contact, iar curierul îl cere. Vine din ERP odată cu comanda.");
        }
        $settings = $this->settings->load();
        $company  = $settings->company;
        $street   = static fn (?string $street, ?string $number) => trim(($street ?? '') . ' ' . ($number ?? ''));

        return new ShipmentRequest(
            shipment: $shipment,
            from: new Address($company->name, $company->name, $street($company->street, $company->number), $settings->depot->name, $settings->depot->county, $company->postalCode),
            to: new Address($order->client, $order->client, $street($order->street, $order->streetNo), $order->city, $order->county, $order->postalCode ?? '', $order->phone, $order->email ?? ''),
            parcels: array_map(static fn (Package $p) => ['l' => $p->l, 'w' => $p->w, 'h' => $p->h, 'kg' => $p->kg], $order->packages),
            contents: is_string($order->lines[0]['name'] ?? null) ? $order->lines[0]['name'] : 'Colete',
        );
    }

    private function booked(Shipment $booked, string $note, string $source): Shipment
    {
        $saved = $this->shipments->save($booked);
        $this->event($saved, $note, $source);
        $this->history->record(Action::ShipmentBooked, $saved->orderNumber, ['carrier' => $this->carrierOf($saved)->name, 'awb' => $saved->awb]);

        return $saved;
    }

    private function gatewayOf(Shipment $shipment): CarrierGateway
    {
        $carrier = $this->carrierOf($shipment);

        return $this->gateways->for($carrier) ?? throw new InvalidTransition("{$carrier->name} nu are integrare: AWB-ul se scrie de mână.");
    }

    private function carrierOf(Shipment $shipment): Carrier
    {
        return $this->carriers()->get($shipment->carrierId);
    }

    private function carriers(): Carriers
    {
        return $this->settings->load()->rules->carriers;
    }

    private function get(int $id): Shipment
    {
        return $this->shipments->find($id) ?? throw new InvalidTransition('Expedierea nu există.');
    }

    private function event(Shipment $shipment, string $note, string $source = ShipmentEvent::MANUAL): void
    {
        if ($shipment->id === null) {
            throw new LogicException('O expediere salvată are id.');
        }
        $this->shipments->addEvent($shipment->id, new ShipmentEvent($shipment->updatedAt, $shipment->status, $note, $source));
    }
}
