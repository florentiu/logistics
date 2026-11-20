<?php

namespace Tms\Shipping\Gateway;

/** Ce întoarce transportatorul la generarea AWB-ului. */
final readonly class Booking
{
    /**
     * @param ?string $trackingUrl pagina de urmărire pentru client
     * @param ?string $externalRef ce îi trebuie transportatorului mai târziu (la Innoship: curierul ales)
     */
    public function __construct(public string $awb, public ?string $trackingUrl = null, public ?string $externalRef = null)
    {
    }
}
