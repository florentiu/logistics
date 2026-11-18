<?php

namespace Tests\Support;

use Tms\Settings\Company;

/**
 * Datele fixe ale testelor (tests/Support/fixtures/): 3 dube și comenzile din
 * 12–18.11.2026, până la 17:00. Sunt doar pentru teste; aplicația nu le folosește.
 * Planul zilei fixe = comenzile de la 17.11, 16:00 până la 18.11, 16:00.
 */
final class TestData
{
    public const NOW = '2026-11-18 17:00:00';

    /** @return list<array<string, mixed>> rândurile tabelei vehicles */
    public static function fleet(): array
    {
        return self::read('fleet');
    }

    /** @return list<array<string, mixed>> rândurile tabelei orders, în ordinea primirii */
    public static function orders(): array
    {
        return self::read('orders');
    }

    /** Firma de test, cu toate datele pentru e-Transport. */
    public static function company(): Company
    {
        return new Company(name: 'Firma Test SRL', cui: '12345678', street: 'Str. Depozitului', number: '7', postalCode: '010101');
    }

    private static function read(string $name): array
    {
        return json_decode(file_get_contents(__DIR__ . "/fixtures/{$name}.json"), true, flags: JSON_THROW_ON_ERROR);
    }
}
