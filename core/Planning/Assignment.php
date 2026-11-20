<?php

namespace Tms\Planning;

use Tms\Orders\Order;
use Tms\Transport\Carrier;
use Tms\Transport\Method;

/**
 * O comandă cât timp se face planul: regulile o mută dintr-un loc în altul
 * (pe o cursă, neplanificată, cu un cost). Trăiește doar în Planner; la sfârșit
 * devine un PlannedOrder, care nu se mai schimbă.
 */
final class Assignment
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
        private ?Carrier $carrier,
        private string $reason,
    ) {
    }

    public function method(): Method
    {
        return $this->method;
    }

    /** Transportatorul, dacă pleacă prin curierat. */
    public function carrier(): ?Carrier
    {
        return $this->carrier;
    }

    public function is(Method $method): bool
    {
        return $this->method === $method;
    }

    public function isOnTheWay(): bool
    {
        return $this->onTheWay;
    }

    public function detour(): ?int
    {
        return $this->detour;
    }

    public function assignTo(string $vehicleId): void
    {
        $this->vehicleId = $vehicleId;
    }

    /** O comandă mică luată de mașină, pentru că e la $detourKm de drumul ei. */
    public function pickUpOnTheWay(float $detourKm): void
    {
        $this->method   = Method::Flota;
        $this->carrier  = null;
        $this->onTheWay = true;
        $this->detour   = (int) round($detourKm);
    }

    public function leaveUnplanned(string $reason): void
    {
        $this->method  = Method::Neplanificat;
        $this->carrier = null;
        $this->reason  = $reason;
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

    /** Ce s-a hotărât pentru comandă, ca rezultat care nu se mai schimbă. */
    public function result(): PlannedOrder
    {
        return new PlannedOrder(
            order: $this->order,
            method: $this->method,
            carrier: $this->carrier,
            reason: $this->reason,
            km: $this->km,
            big: $this->big,
            manual: $this->manual,
            pinnedVehicle: $this->pinnedVehicle,
            vehicleId: $this->vehicleId,
            stop: $this->stop,
            onTheWay: $this->onTheWay,
            detour: $this->detour,
            cost: $this->cost,
        );
    }
}
