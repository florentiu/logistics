<?php

namespace App\Attention;

/**
 * Ce e de rezolvat într-un modul (Module::attention()), din datele lui de acum:
 * comenzi neplanificate, expedieri cu probleme, date lipsă pentru declarații.
 * Fără nimic de rezolvat, lista e goală.
 */
interface AttentionSource
{
    /** @return list<Attention> */
    public function items(): array;
}
