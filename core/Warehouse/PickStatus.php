<?php

namespace Tms\Warehouse;

/** Drumul listei de culegere a unei comenzi: de cules, culeasă (în zona de expediere), încărcată. */
enum PickStatus: string
{
    case Open   = 'open';
    case Picked = 'picked';
    case Loaded = 'loaded';

    public function title(): string
    {
        return match ($this) {
            self::Open   => 'De cules',
            self::Picked => 'La expediere',
            self::Loaded => 'Încărcată',
        };
    }
}
