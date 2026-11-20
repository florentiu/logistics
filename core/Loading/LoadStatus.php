<?php

namespace Tms\Loading;

/** Unde e o încărcătură: se mai culege, e gata de încărcat sau a plecat. */
enum LoadStatus: string
{
    case Picking = 'picking';
    case Ready   = 'ready';
    case Loaded  = 'loaded';

    public function title(): string
    {
        return match ($this) {
            self::Picking => 'Se culege',
            self::Ready   => 'Gata de încărcare',
            self::Loaded  => 'Încărcată',
        };
    }

    /** Culoarea stării: warning (de așteptat), accent (de făcut acum), success (a plecat). */
    public function tone(): string
    {
        return match ($this) {
            self::Picking => 'warning',
            self::Ready   => 'accent',
            self::Loaded  => 'success',
        };
    }
}
