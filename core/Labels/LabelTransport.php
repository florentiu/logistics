<?php

namespace Tms\Labels;

use Tms\ETransport\ETransport;
use Tms\Orders\Order;
use Tms\Planning\Method;
use Tms\Planning\PlannedOrder;
use Tms\Planning\Trip;

/** Cu ce pleacă coletele unei comenzi, cum scrie pe foaie. */
final readonly class LabelTransport
{
    /**
     * @param ?string $method o metodă („flota”, „curier”…), „maine” sau null dacă nu știm
     * @param ?int    $stop   oprirea pe cursă
     */
    public function __construct(public ?string $method, public ?int $stop = null, public ?Trip $trip = null)
    {
    }

    public static function onTrip(Trip $trip, PlannedOrder $stop): self
    {
        return new self(Method::Flota->value, $stop->stop(), $trip);
    }

    public function label(): string
    {
        return match ($this->method) {
            'maine'                     => 'Planul de mâine',
            Method::Neplanificat->value => 'De planificat', // pe foaie: încă de hotărât
            null                        => '—',
            default                     => Method::tryFrom($this->method)?->label() ?? '—',
        };
    }

    /** Blocul „transport” al foii; UIT-ul se cere doar pe flota proprie, peste prag. */
    public function toArray(Order $order): array
    {
        return [
            'method'      => $this->method,
            'label'       => $this->label(),
            'plate'       => $this->trip?->vehicle->plate,
            'destination' => $this->trip?->destination,
            'stop'        => $this->stop,
            'stops'       => $this->trip !== null ? count($this->trip->stops) : null,
            'uitRequired' => $this->method === Method::Flota->value && ETransport::isRequired($order),
            'uit'         => '',
            'awb'         => '',
        ];
    }
}
