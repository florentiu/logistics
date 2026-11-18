<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Orders\Order;

/**
 * O comandă în planul zilei: pe unde pleacă și de ce, iar pentru flotă pe ce
 * mașină și la a câta oprire.
 */
final class PlannedOrder
{
    private ?string $vehicleId = null;
    private ?int $stop         = null;
    private bool $onTheWay     = false; // comandă mică luată de mașină pentru că e pe drum
    private ?int $detour       = null;  // km în plus pentru ea
    private int|float $cost    = 0;

    /**
     * @param int     $km            distanța pe drum de la depozit
     * @param bool    $manual        mutată de dispecer
     * @param ?string $pinnedVehicle mașina aleasă de dispecer
     */
    public function __construct(
        public readonly Order $order,
        public readonly int $km,
        public readonly bool $big,
        public readonly bool $manual,
        public readonly ?string $pinnedVehicle,
        private Method $method,
        private string $reason,
    ) {
    }

    public function method(): Method
    {
        return $this->method;
    }

    public function is(Method $method): bool
    {
        return $this->method === $method;
    }

    public function reason(): string
    {
        return $this->reason;
    }

    public function vehicleId(): ?string
    {
        return $this->vehicleId;
    }

    /** A câta oprire e pe cursă (null dacă nu pleacă cu flota). */
    public function stop(): ?int
    {
        return $this->stop;
    }

    public function isOnTheWay(): bool
    {
        return $this->onTheWay;
    }

    public function detour(): ?int
    {
        return $this->detour;
    }

    public function cost(): int|float
    {
        return $this->cost;
    }

    public function assignTo(string $vehicleId): void
    {
        $this->vehicleId = $vehicleId;
    }

    /** O comandă mică luată de mașină, pentru că e la $detourKm de drumul ei. */
    public function pickUpOnTheWay(float $detourKm): void
    {
        $this->method   = Method::Flota;
        $this->onTheWay = true;
        $this->detour   = (int) round($detourKm);
    }

    public function leaveUnplanned(string $reason): void
    {
        $this->method = Method::Neplanificat;
        $this->reason = $reason;
    }

    public function stopAt(int $stop, string $reason): void
    {
        $this->stop   = $stop;
        $this->reason = $reason;
    }

    public function charge(int|float $cost): void
    {
        $this->cost = $cost;
    }

    /** Forma din JSON-ul planului. */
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
            'method'        => $this->method->value,
            'reason'        => $this->reason,
        ];
    }
}
