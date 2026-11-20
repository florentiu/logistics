<?php

namespace App\Synthetic;

use Random\Randomizer;

/** CUI-uri pentru firmele din datele sintetice (clienți, furnizori): valide, cu cifra de control. */
final class Cui
{
    /** Cheia de control a CUI-ului (ANAF): ponderile cifrelor, aliniate la dreapta pe 9 poziții. */
    private const KEY = '753217532';

    public static function random(Randomizer $random): string
    {
        $digits = (string) $random->getInt(1000000, 49999999);

        return $digits . self::control($digits);
    }

    /** E $cui un CUI cu cifra de control corectă? */
    public static function isValid(string $cui): bool
    {
        return preg_match('/^\d{2,10}$/', $cui) === 1 && self::control(substr($cui, 0, -1)) === (int) substr($cui, -1);
    }

    private static function control(string $digits): int
    {
        $padded = str_pad($digits, 9, '0', STR_PAD_LEFT);
        $sum    = 0;
        foreach (str_split(self::KEY) as $i => $weight) {
            $sum += (int) $padded[$i] * (int) $weight;
        }
        $control = $sum * 10 % 11;

        return $control === 10 ? 0 : $control;
    }
}
