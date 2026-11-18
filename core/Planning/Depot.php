<?php

namespace Tms\Planning;

use Tms\Geo\Locations;
use Tms\Geo\Point;

/** Depozitul: locul de unde pleacă și unde se întorc mașinile. */
final readonly class Depot
{
    /** Depozitul implicit (până îl alegi în Setări). */
    public const DEFAULT = 'București';

    public function __construct(
        public string $name,
        public string $county,
        public string $zone,
        public Point $point,
    ) {
    }

    /** Localitatea depozitului din Setări sau, dacă nu o găsim, cea implicită. */
    public static function locate(?string $name): self
    {
        $city = Locations::city((string) $name) ?? Locations::city(self::DEFAULT);

        return new self($city['name'], $city['county'], $city['zone'], Point::of($city));
    }

    /** @return array{name: string, county: string, zone: string, lat: float, lng: float} */
    public function toArray(): array
    {
        return ['name' => $this->name, 'county' => $this->county, 'zone' => $this->zone, 'lat' => $this->point->lat, 'lng' => $this->point->lng];
    }
}
