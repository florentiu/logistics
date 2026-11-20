<?php

namespace Tms\Shared;

/** O cantitate, pentru oameni: fără zecimale dacă e întreagă („1.150”), altfel cu două („2,50”). */
final class Quantity
{
    public static function format(float $quantity): string
    {
        return number_format($quantity, fmod($quantity, 1.0) === 0.0 ? 0 : 2, ',', '.');
    }
}
