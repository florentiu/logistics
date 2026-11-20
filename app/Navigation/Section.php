<?php

namespace App\Navigation;

use App\Modules\Area;
use App\Modules\MenuItem;

/** O secțiune din navigare, cu paginile ei pornite pentru firmă (taburile de sub bara de sus). */
final readonly class Section
{
    /** @param non-empty-list<MenuItem> $pages în ordinea taburilor */
    public function __construct(public Area $area, public array $pages)
    {
    }

    /** Pagina în care intri când alegi secțiunea. */
    public function first(): MenuItem
    {
        return $this->pages[0];
    }
}
