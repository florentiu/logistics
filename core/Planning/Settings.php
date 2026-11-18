<?php

namespace Tms\Planning;

use Tms\Geo\Locations;

/** Setările planificării: valorile implicite și verificarea celor trimise din Setări. */
final class Settings
{
    public const DEFAULTS = [
        'cutoff'       => '16:00', // până la ora asta se primesc comenzile pentru planul zilei
        'planningEnd'  => '19:00', // până la ora asta trebuie confirmat planul
        'depot'        => Depot::DEFAULT,
        'bigParcels'   => 8,       // comandă mare de la ... cutii
        'bigM3'        => 0.6,     // ... sau de la ... m³ (sau dacă are palet)
        'maxRouteKm'   => 800,     // cursa unei mașini pe zi (dus-întors) nu trece automat de atât
        'maxDetourKm'  => 15,      // coletele mici la cel mult atâția km de drumul mașinii merg cu ea
        'maxDetourBigKm' => 60,    // comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât
        'costPerKm'    => 2.5,
        'rates'        => [
            'platforma' => ['perParcel' => 18], // lei pe colet
            'curier'    => ['perParcel' => 16],
        ],
        // Firma care declară în RO e-Transport și adresa depozitului (locul de plecare)
        'company' => [
            'name'       => '', // se completează în Setări
            'cui'        => '',
            'street'     => '',
            'number'     => '',
            'postalCode' => '',
            'logoFile'    => '', // logo-ul firmei (încărcat din Setări), pus pe dube
            'logoVersion' => 0,
        ],
        'smallByZone' => [
            'bucuresti-ilfov'   => 'curier',
            'muntenia'          => 'platforma',
            'oltenia'           => 'platforma',
            'dobrogea'          => 'curier',
            'moldova'           => 'platforma',
            'transilvania'      => 'platforma',
            'banat'             => 'curier',
            'crisana-maramures' => 'curier',
        ],
    ];

    /** Setările salvate peste valorile implicite. */
    public static function withDefaults(array $saved): array
    {
        $settings = array_replace_recursive(self::DEFAULTS, $saved);
        // setări vechi: planificarea nu mai e pe rază și nu mai ține cont de greutate
        unset($settings['bigKg'], $settings['rates']['platforma']['perKg'], $settings['rates']['curier']['perKg']);

        return $settings;
    }

    /**
     * Verifică setările trimise din pagina Setări.
     *
     * @param array $current setările de acum (logo-ul nu vine din formular, se păstrează)
     *
     * @return array{0: array, 1: array<string, string>} [setări curate, erori pe câmp]
     */
    public static function validate(array $in, array $current): array
    {
        $errors = [];
        $out    = self::DEFAULTS;

        foreach (['cutoff', 'planningEnd'] as $key) {
            $value = $in[$key] ?? null;
            if (is_string($value) && preg_match('/^([01]\d|2[0-3]):[0-5]\d$/', $value)) {
                $out[$key] = $value;
            } else {
                $errors[$key] = 'Ora nu e validă.';
            }
        }
        if (! isset($errors['cutoff']) && ! isset($errors['planningEnd']) && $out['planningEnd'] <= $out['cutoff']) {
            $errors['planningEnd'] = 'Trebuie să fie după ora limită pentru comenzi.';
        }

        if (in_array($in['depot'] ?? null, Locations::cityNames(), true)) {
            $out['depot'] = $in['depot'];
        } else {
            $errors['depot'] = 'Alege o localitate din listă.';
        }

        $number = static fn ($v): ?float => is_numeric($v) && (float) $v >= 0 ? (float) $v : null;
        foreach (['bigParcels', 'bigM3', 'maxRouteKm', 'maxDetourKm', 'maxDetourBigKm', 'costPerKm'] as $key) {
            $value = $number($in[$key] ?? null);
            if ($value === null) {
                $errors[$key] = 'Trebuie să fie un număr pozitiv.';
            } else {
                $out[$key] = $value;
            }
        }
        foreach (['platforma', 'curier'] as $method) {
            foreach (['perParcel'] as $key) {
                $value = $number($in['rates'][$method][$key] ?? null);
                if ($value === null) {
                    $errors["{$method}.{$key}"] = 'Trebuie să fie un număr pozitiv.';
                } else {
                    $out['rates'][$method][$key] = $value;
                }
            }
        }
        // Firma (pentru e-Transport): câmpurile goale se pot completa mai târziu
        $text = static fn ($v, int $max): string => mb_substr(trim((string) $v), 0, $max);
        $out['company'] = [
            'name'       => $text($in['company']['name'] ?? '', 200),
            'cui'        => preg_replace('/^RO/i', '', $text($in['company']['cui'] ?? '', 15)),
            'street'     => $text($in['company']['street'] ?? '', 100),
            'number'     => $text($in['company']['number'] ?? '', 20),
            'postalCode' => $text($in['company']['postalCode'] ?? '', 20),
        ];
        // logo-ul nu vine din formular: îl păstrăm pe cel încărcat
        $out['company']['logoFile']    = $current['company']['logoFile'] ?? '';
        $out['company']['logoVersion'] = $current['company']['logoVersion'] ?? 0;

        if ($out['company']['name'] === '') {
            $errors['company.name'] = 'Completează denumirea firmei.';
        }
        if ($out['company']['cui'] !== '' && ! preg_match('/^(\d{2,10}|\d{13})$/', $out['company']['cui'])) {
            $errors['company.cui'] = 'CUI-ul are doar cifre (fără RO).';
        }

        foreach (array_keys(Locations::ZONES) as $zone) {
            $value = $in['smallByZone'][$zone] ?? null;
            if (in_array($value, ['platforma', 'curier'], true)) {
                $out['smallByZone'][$zone] = $value;
            } else {
                $errors["small:{$zone}"] = 'Alege platforma sau curierul.';
            }
        }

        return [$out, $errors];
    }
}
