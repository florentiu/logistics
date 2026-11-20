<?php

namespace App\Modules;

/**
 * Secțiunile aplicației: domeniile mari ale produsului, în care își pun modulele
 * paginile (MenuItem). Secțiunile apar în bara de sus, iar paginile secțiunii curente,
 * ca taburi sub ea. Ordinea cazurilor e ordinea din bară: drumul mărfii (sosiri →
 * depozit → transport), apoi ce ține de firmă.
 *
 * O secțiune nouă (de exemplu Sosiri sau Depozit) e un caz nou aici, pus la locul lui
 * în ordine. Apare singură în bara de sus de îndată ce un modul pornit are pagini în ea.
 * („Zonă” înseamnă în aplicație zona de livrare; de aceea, pentru oameni, „secțiune”.)
 */
enum Area: string
{
    case Inbound        = 'inbound';
    case Warehouse      = 'warehouse';
    case Transport      = 'transport';
    case Administration = 'admin';

    public function title(): string
    {
        return match ($this) {
            self::Inbound        => 'Sosiri',
            self::Warehouse      => 'Depozit',
            self::Transport      => 'Transport',
            self::Administration => 'Administrare',
        };
    }

    /** Ce găsești în secțiune, în câteva cuvinte (un rând în panoul cu toate paginile). */
    public function description(): string
    {
        return match ($this) {
            self::Inbound        => 'Avize, poartă, rampe, recepție',
            self::Warehouse      => 'Stoc, depozitare, locații',
            self::Transport      => 'Comenzi, plan, curse, expedieri',
            self::Administration => 'Firma, regulile, aspectul',
        };
    }

    /** Stă în bara de sus? Administrarea nu: e în meniul contului (și în panoul cu toate paginile). */
    public function inShellBar(): bool
    {
        return $this !== self::Administration;
    }
}
