<?php

namespace App\Synthetic;

/**
 * Datele sintetice ale unui modul (Module::synthetic()), pentru firma de dezvoltare,
 * cât timp nu există date reale (sincronizarea cu ERP-ul). Le pune doar comanda
 * `php artisan tms:date-sintetice` (niciodată în producție, niciodată din aplicație).
 *
 * Fiecare sursă scrie doar în tabelele modulului ei, prin serviciile din nucleu, deci
 * datele trec prin aceleași reguli ca cele reale. Rulează în două etape, pentru toate
 * modulele pornite, în ordinea din config/modules.php:
 *
 *   receive()  ce intră din afară până acum: comenzi, vehicule (întâi la toate modulele)
 *   operate()  ce fac oamenii și transportatorii cu ele: planuri confirmate, AWB, stări
 *
 * Amândouă completează doar intervalul nou al cronologiei ($timeline->from, $timeline->until],
 * deci comanda se poate rula oricând din nou: aduce firma la zi, fără să dubleze nimic.
 */
interface SyntheticSource
{
    /** @return ?string ce a adăugat, pentru raportul comenzii (null: nimic) */
    public function receive(Timeline $timeline): ?string;

    /** @return ?string ce a făcut, pentru raportul comenzii (null: nimic) */
    public function operate(Timeline $timeline): ?string;
}
