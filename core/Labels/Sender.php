<?php

namespace Tms\Labels;

use Tms\Geo\Locations;
use Tms\Settings\Company;
use Tms\Settings\Depot;

/** Expeditorul de pe foaie: firma (din Setări) și localitatea depozitului. */
final readonly class Sender
{
    public function __construct(
        public string $name,
        public ?string $cui,
        public string $street,
        public string $city,
        public string $county,
    ) {
    }

    public static function of(Company $company, Depot $depot): self
    {
        return new self(
            name: $company->name,
            cui: $company->cui ?: null,
            street: trim($company->street . ' ' . $company->number),
            city: $depot->name,
            county: Locations::COUNTY_NAMES[$depot->county] ?? $depot->county,
        );
    }

    /** @return array{name: string, cui: ?string, street: string, city: string, county: string} */
    public function toArray(): array
    {
        return ['name' => $this->name, 'cui' => $this->cui, 'street' => $this->street, 'city' => $this->city, 'county' => $this->county];
    }
}
