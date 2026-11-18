<?php

namespace Tms\Labels;

use Tms\Geo\Locations;
use Tms\Orders\Order;

/** Destinatarul de pe foaie: din comandă, cu județul scris întreg. Se poate corecta. */
final readonly class Recipient
{
    use Correctable;

    public function __construct(
        public string $name,
        public ?string $cui,
        public string $street,
        public string $city,
        public string $county,
        public ?string $postal,
    ) {
    }

    public static function of(Order $order): self
    {
        return new self(
            name: $order->client,
            cui: $order->clientCui,
            street: trim(($order->street ?? '') . ' ' . ($order->streetNo ?? '')),
            city: $order->city,
            county: Locations::COUNTY_NAMES[$order->county] ?? $order->county,
            postal: $order->postalCode,
        );
    }

    /** @return array{name: string, cui: ?string, street: string, city: string, county: string, postal: ?string} */
    public function toArray(): array
    {
        return ['name' => $this->name, 'cui' => $this->cui, 'street' => $this->street, 'city' => $this->city, 'county' => $this->county, 'postal' => $this->postal];
    }
}
