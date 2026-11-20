<?php

namespace Tms\Transport;

/**
 * Cum pleacă o comandă: cu flota proprie, prin curierat (un transportator din Setări,
 * vezi Carrier) sau încă nu știm.
 */
enum Method: string
{
    case Neplanificat = 'neplanificat';
    case Flota        = 'flota';
    case Curierat     = 'curierat';

    /** Titlul unei coloane sau al unui grup de comenzi („Flota proprie”). */
    public function title(): string
    {
        return match ($this) {
            self::Neplanificat => 'Neplanificate',
            self::Flota        => 'Flota proprie',
            self::Curierat     => 'Curierat',
        };
    }

    /** Pentru o singură comandă („Mașina proprie”). */
    public function label(): string
    {
        return match ($this) {
            self::Neplanificat => 'Neplanificat',
            self::Flota        => 'Mașina proprie',
            self::Curierat     => 'Curierat',
        };
    }
}
