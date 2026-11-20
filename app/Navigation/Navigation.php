<?php

namespace App\Navigation;

use App\Modules\MenuItem;
use App\Modules\Modules;

/**
 * Navigarea aplicației, din paginile modulelor pornite pentru firmă (Module::menu()):
 * secțiunile (Section), în ordinea din Area, fiecare cu paginile ei. Din ea se fac bara
 * de sus (secțiunile), taburile secțiunii curente, meniul contului (Administrare) și
 * panoul cu toate paginile. Pagina principală (/) nu e în nicio secțiune: o deschide
 * sigla din bara de sus.
 */
final class Navigation
{
    /** @var list<Section>|null */
    private ?array $sections = null;

    public function __construct(private readonly Modules $modules)
    {
    }

    /** @return list<Section> toate secțiunile cu pagini, în ordine */
    public function sections(): array
    {
        if ($this->sections !== null) {
            return $this->sections;
        }
        $byArea = [];
        foreach ($this->modules->menu() as $item) {
            $byArea[$item->area->value][] = $item;
        }

        return $this->sections = array_values(array_map(
            static fn (array $pages) => new Section($pages[0]->area, $pages),
            $byArea,
        ));
    }

    /** @return list<Section> secțiunile din bara de sus */
    public function bar(): array
    {
        return array_values(array_filter($this->sections(), static fn (Section $s) => $s->area->inShellBar()));
    }

    /** @return list<Section> secțiunile din meniul contului (Administrare) */
    public function account(): array
    {
        return array_values(array_filter($this->sections(), static fn (Section $s) => ! $s->area->inShellBar()));
    }

    /** Are firma un panou principal (al unui modul pornit)? Altfel, / duce la prima pagină. */
    public function hasHome(): bool
    {
        return $this->modules->home() !== null;
    }

    /** Pagina de la adresa $path („planning”, „labels/x”) sau null (pagina principală, o adresă fără pagină). */
    public function pageAt(string $path): ?MenuItem
    {
        $found = null;
        foreach ($this->sections() as $section) {
            foreach ($section->pages as $page) {
                if (self::isActive($page->url, $path) && strlen($page->url) > strlen($found->url ?? '')) {
                    $found = $page; // cea mai lungă adresă care se potrivește: pagina, nu cea de deasupra ei
                }
            }
        }

        return $found;
    }

    /** Secțiunea paginii de la adresa $path, sau null. */
    public function sectionOf(string $path): ?Section
    {
        $page = $this->pageAt($path);

        return $page === null ? null : array_find($this->sections(), static fn (Section $s) => $s->area === $page->area);
    }

    /** Prima pagină din bara de sus: unde duce pagina principală când niciun modul pornit nu are panou. */
    public function firstPage(): ?MenuItem
    {
        return ($this->bar()[0] ?? $this->sections()[0] ?? null)?->first();
    }

    /** E pagina $url (sau una de sub ea) cea de la adresa $path? */
    public static function isActive(string $url, string $path): bool
    {
        $path = trim($path, '/');

        return $path === $url || str_starts_with($path, $url . '/');
    }
}
