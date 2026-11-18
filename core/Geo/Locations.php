<?php

namespace Tms\Geo;

/**
 * Datele de referință: zonele de livrare, localitățile (cu coordonate) și județele.
 * Le folosesc planificarea, setările, foile pentru colete și e-Transport.
 */
final class Locations
{
    public const ZONES = [
        'bucuresti-ilfov'   => 'București-Ilfov',
        'muntenia'          => 'Muntenia',
        'oltenia'           => 'Oltenia',
        'dobrogea'          => 'Dobrogea',
        'moldova'           => 'Moldova',
        'transilvania'      => 'Transilvania',
        'banat'             => 'Banat',
        'crisana-maramures' => 'Crișana-Maramureș',
    ];

    /** [localitate, județ, zonă, lat, lng] */
    public const CITIES = [
        ['București', 'B', 'bucuresti-ilfov', 44.4268, 26.1025],
        ['Voluntari', 'IF', 'bucuresti-ilfov', 44.4925, 26.1914],
        ['Otopeni', 'IF', 'bucuresti-ilfov', 44.55, 26.07],
        ['Ploiești', 'PH', 'muntenia', 44.9419, 26.0225],
        ['Pitești', 'AG', 'muntenia', 44.8565, 24.8692],
        ['Târgoviște', 'DB', 'muntenia', 44.9254, 25.4567],
        ['Buzău', 'BZ', 'muntenia', 45.15, 26.8333],
        ['Giurgiu', 'GR', 'muntenia', 43.9037, 25.9699],
        ['Slobozia', 'IL', 'muntenia', 44.5639, 27.3661],
        ['Craiova', 'DJ', 'oltenia', 44.3302, 23.7949],
        ['Râmnicu Vâlcea', 'VL', 'oltenia', 45.0997, 24.3693],
        ['Târgu Jiu', 'GJ', 'oltenia', 45.035, 23.2747],
        ['Slatina', 'OT', 'oltenia', 44.4297, 24.3644],
        ['Constanța', 'CT', 'dobrogea', 44.1598, 28.6348],
        ['Tulcea', 'TL', 'dobrogea', 45.1716, 28.7914],
        ['Mangalia', 'CT', 'dobrogea', 43.8167, 28.5833],
        ['Iași', 'IS', 'moldova', 47.1585, 27.6014],
        ['Bacău', 'BC', 'moldova', 46.567, 26.9146],
        ['Suceava', 'SV', 'moldova', 47.6514, 26.2556],
        ['Galați', 'GL', 'moldova', 45.4353, 28.008],
        ['Focșani', 'VN', 'moldova', 45.6967, 27.1844],
        ['Târgu Mureș', 'MS', 'transilvania', 46.5425, 24.5575],
        ['Reghin', 'MS', 'transilvania', 46.7756, 24.7083],
        ['Sighișoara', 'MS', 'transilvania', 46.2197, 24.7964],
        ['Luduș', 'MS', 'transilvania', 46.4778, 24.0961],
        ['Târnăveni', 'MS', 'transilvania', 46.3306, 24.27],
        ['Cluj-Napoca', 'CJ', 'transilvania', 46.7712, 23.6236],
        ['Bistrița', 'BN', 'transilvania', 47.1333, 24.4833],
        ['Brașov', 'BV', 'transilvania', 45.6427, 25.5887],
        ['Sibiu', 'SB', 'transilvania', 45.7983, 24.1256],
        ['Alba Iulia', 'AB', 'transilvania', 46.0733, 23.5805],
        ['Miercurea Ciuc', 'HR', 'transilvania', 46.3594, 25.8017],
        ['Odorheiu Secuiesc', 'HR', 'transilvania', 46.305, 25.2967],
        ['Sfântu Gheorghe', 'CV', 'transilvania', 45.8636, 25.7875],
        ['Timișoara', 'TM', 'banat', 45.7489, 21.2087],
        ['Arad', 'AR', 'banat', 46.1866, 21.3123],
        ['Reșița', 'CS', 'banat', 45.3008, 21.8892],
        ['Oradea', 'BH', 'crisana-maramures', 47.0465, 21.9189],
        ['Baia Mare', 'MM', 'crisana-maramures', 47.6567, 23.585],
        ['Satu Mare', 'SM', 'crisana-maramures', 47.79, 22.89],
    ];

    /** Denumirile județelor, după indicativ. */
    public const COUNTY_NAMES = [
        'AB' => 'Alba', 'AR' => 'Arad', 'AG' => 'Argeș', 'BC' => 'Bacău', 'BH' => 'Bihor', 'BN' => 'Bistrița-Năsăud',
        'BT' => 'Botoșani', 'BV' => 'Brașov', 'BR' => 'Brăila', 'BZ' => 'Buzău', 'CS' => 'Caraș-Severin', 'CL' => 'Călărași',
        'CJ' => 'Cluj', 'CT' => 'Constanța', 'CV' => 'Covasna', 'DB' => 'Dâmbovița', 'DJ' => 'Dolj', 'GL' => 'Galați',
        'GR' => 'Giurgiu', 'GJ' => 'Gorj', 'HR' => 'Harghita', 'HD' => 'Hunedoara', 'IL' => 'Ialomița', 'IS' => 'Iași',
        'IF' => 'Ilfov', 'MM' => 'Maramureș', 'MH' => 'Mehedinți', 'B' => 'București', 'MS' => 'Mureș', 'NT' => 'Neamț',
        'OT' => 'Olt', 'PH' => 'Prahova', 'SM' => 'Satu Mare', 'SJ' => 'Sălaj', 'SB' => 'Sibiu', 'SV' => 'Suceava',
        'TR' => 'Teleorman', 'TM' => 'Timiș', 'TL' => 'Tulcea', 'VS' => 'Vaslui', 'VL' => 'Vâlcea', 'VN' => 'Vrancea',
    ];

    /** @return array{name: string, county: string, zone: string, lat: float, lng: float}|null */
    public static function city(string $name): ?array
    {
        foreach (self::CITIES as [$city, $county, $zone, $lat, $lng]) {
            if ($city === $name) {
                return ['name' => $city, 'county' => $county, 'zone' => $zone, 'lat' => $lat, 'lng' => $lng];
            }
        }

        return null;
    }

    /** @return list<string> */
    public static function cityNames(): array
    {
        return array_column(self::CITIES, 0);
    }
}
