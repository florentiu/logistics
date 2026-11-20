<?php

namespace Tms\Shipping\Gateway;

/** O adresă pentru transportator: cine, unde și cum îl găsește curierul. */
final readonly class Address
{
    public function __construct(
        public string $name,
        public string $contact,
        public string $street,
        public string $city,
        public string $county,
        public string $postalCode = '',
        public string $phone = '',
        public string $email = '',
        public string $country = 'RO',
    ) {
    }
}
