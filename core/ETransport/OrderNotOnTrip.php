<?php

namespace Tms\ETransport;

final class OrderNotOnTrip extends DeclarationException
{
    public function __construct(string $orderNumber, string $plate)
    {
        parent::__construct("Comanda {$orderNumber} nu e pe cursa {$plate}.");
    }
}
