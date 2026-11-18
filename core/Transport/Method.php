<?php

namespace Tms\Transport;

/** Cum pleacă o comandă: cu flota proprie, prin platformă, prin curier sau încă nu știm. */
enum Method: string
{
    case Neplanificat = 'neplanificat';
    case Flota        = 'flota';
    case Platforma    = 'platforma';
    case Curier       = 'curier';

    /** Titlul unei coloane sau al unui grup de comenzi („Flota proprie”). */
    public function title(): string
    {
        return match ($this) {
            self::Neplanificat => 'Neplanificate',
            self::Flota        => 'Flota proprie',
            self::Platforma    => 'Platformă curierat',
            self::Curier       => 'Curier',
        };
    }

    /** Pentru o singură comandă („Mașina proprie”). */
    public function label(): string
    {
        return match ($this) {
            self::Neplanificat => 'Neplanificat',
            self::Flota        => 'Mașina proprie',
            self::Platforma    => 'Platformă curierat',
            self::Curier       => 'Curier',
        };
    }

    /** @return array<string, string> cheie → titlu, în ordinea din plan */
    public static function titles(): array
    {
        $titles = [];
        foreach (self::cases() as $method) {
            $titles[$method->value] = $method->title();
        }

        return $titles;
    }
}
