<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Orders\Order;
use Tms\Transport\Carrier;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * O comandă în planul zilei, gata hotărâtă: pe unde pleacă și de ce, iar pentru
 * flotă pe ce mașină și la a câta oprire, pentru curierat prin ce transportator. Nu se mai schimbă (o face Assignment::result).
 */
final readonly class PlannedOrder
{
    /**
     * @param int     $km            distanța pe drum de la depozit
     * @param bool    $manual        mutată de dispecer
     * @param ?string $pinnedVehicle mașina aleasă de dispecer
     * @param ?int    $stop          a câta oprire e pe cursă (null dacă nu pleacă cu flota)
     * @param bool    $onTheWay      comandă mică luată de mașină pentru că e pe drum
     * @param ?int    $detour        km în plus pentru ea
     */
    public function __construct(
        public Order $order,
        public Method $method,
        public ?Carrier $carrier,
        public string $reason,
        public int $km,
        public bool $big,
        public bool $manual,
        public ?string $pinnedVehicle,
        public ?string $vehicleId,
        public ?int $stop,
        public bool $onTheWay,
        public ?int $detour,
        public int|float $cost,
    ) {
    }

    public function is(Method $method): bool
    {
        return $this->method === $method;
    }

    /** Coloana din plan: „neplanificat”, „flota” sau cheia transportatorului. */
    public function lane(): string
    {
        return $this->carrier->id ?? $this->method->value;
    }

    public function transport(): OrderTransport
    {
        return $this->carrier !== null ? OrderTransport::byCarrier($this->carrier, $this->reason) : OrderTransport::by($this->method, $this->reason);
    }

    /**
     * Forma din JSON-ul planului.
     *
     * @return array<string, mixed>
     */
    public function toArray(DateTimeImmutable $now): array
    {
        return $this->order->toArray($now) + [
            'km'            => $this->km,
            'big'           => $this->big,
            'manual'        => $this->manual,
            'vehicleId'     => $this->vehicleId,
            'pinnedVehicle' => $this->pinnedVehicle,
            'stop'          => $this->stop,
            'onTheWay'      => $this->onTheWay,
            'detour'        => $this->detour,
            'cost'          => $this->cost,
            'method'        => $this->lane(),
            'reason'        => $this->reason,
        ];
    }
}
