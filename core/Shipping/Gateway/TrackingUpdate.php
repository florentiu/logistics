<?php

namespace Tms\Shipping\Gateway;

use DateTimeImmutable;
use Tms\Shipping\ShipmentStatus;

/**
 * O stare nouă de la transportator, deja tradusă în stările noastre (cu textul lui, ca
 * notă). Fără dată (null), contează ora la care am aflat-o.
 */
final readonly class TrackingUpdate
{
    public function __construct(public string $awb, public ShipmentStatus $status, public ?DateTimeImmutable $at = null, public string $note = '')
    {
    }
}
