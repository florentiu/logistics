<?php

namespace Tms\Labels;

use Tms\ETransport\ETransport;
use Tms\Orders\Order;
use Tms\Planning\PlannedOrder;
use Tms\Planning\Trip;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/** Cu ce pleacă coletele unei comenzi, cum scrie pe foaie. */
final readonly class LabelTransport
{
    /** @param ?int $stop oprirea pe cursă */
    public function __construct(public OrderTransport $transport, public ?int $stop = null, public ?Trip $trip = null)
    {
    }

    public static function onTrip(Trip $trip, PlannedOrder $stop): self
    {
        return new self(OrderTransport::by(Method::Flota, $stop->reason), $stop->stop, $trip);
    }

    public function label(): string
    {
        $method = $this->transport->method;

        return match (true) {
            $this->transport->tomorrow       => 'Planul de mâine',
            $method === Method::Neplanificat => 'De planificat', // pe foaie: încă de hotărât
            $method !== null                 => $method->label(),
            default                          => '—',
        };
    }

    /** Blocul „transport” al foii; UIT-ul se cere doar pe flota proprie, peste prag. */
    public function toArray(Order $order): array
    {
        return [
            'method'      => $this->transport->key(),
            'label'       => $this->label(),
            'plate'       => $this->trip?->vehicle->plate,
            'destination' => $this->trip?->destination,
            'stop'        => $this->stop,
            'stops'       => $this->trip !== null ? count($this->trip->stops) : null,
            'uitRequired' => $this->transport->method === Method::Flota && ETransport::isRequired($order),
            'uit'         => '',
            'awb'         => '',
        ];
    }
}
