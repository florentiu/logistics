<?php

namespace Tms\Planning;

use Tms\Geo\Locations;

/** Depozitul: locul de unde pleacă și unde se întorc mașinile. */
final class Depot
{
    /** Depozitul implicit (până îl alegi în Setări). */
    public const DEFAULT = 'București';

    /**
     * Localitatea depozitului din Setări sau, dacă nu o găsim, cea implicită.
     *
     * @return array{name: string, county: string, zone: string, lat: float, lng: float}
     */
    public static function locate(?string $name): array
    {
        return Locations::city((string) $name) ?? Locations::city(self::DEFAULT);
    }
}
