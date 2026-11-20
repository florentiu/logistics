<?php

namespace Tms\Shipping\Gateway;

use Closure;
use Tms\Transport\Carrier;

/**
 * Integrările știute (registru): cheia integrării unui transportator („innoship”) →
 * cum se construiește adaptorul pentru el. „manual” nu are adaptor: AWB-ul se scrie
 * de mână. O integrare nouă = încă o intrare, pusă de modulul ei.
 */
final readonly class Gateways
{
    /** @param array<string, Closure(Carrier): CarrierGateway> $factories */
    public function __construct(private array $factories = [])
    {
    }

    /** Adaptorul transportatorului, sau null dacă AWB-ul se scrie de mână. */
    public function for(Carrier $carrier): ?CarrierGateway
    {
        $factory = $this->factories[$carrier->integration] ?? null;

        return $factory !== null ? $factory($carrier) : null;
    }

    public function isAutomatic(Carrier $carrier): bool
    {
        return isset($this->factories[$carrier->integration]);
    }
}
