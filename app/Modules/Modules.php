<?php

namespace App\Modules;

use App\Attention\AttentionSource;
use App\Search\SearchSource;
use App\Synthetic\SyntheticSource;
use Closure;
use LogicException;

/**
 * Modulele platformei (config/modules.php) și care sunt pornite pentru firma curentă.
 *
 * O firmă își alege modulele (lista e în datele ei, în baza centrală; null = toate).
 * Un modul e pornit dacă nu poate fi oprit (platforma) sau dacă firma l-a ales și
 * sunt pornite și modulele de care are nevoie.
 */
final class Modules
{
    /** @var array<string, Module> */
    private array $modules = [];

    /**
     * @param list<Module>                $modules
     * @param Closure(): (list<string>|null) $chosen modulele alese de firma curentă (null = toate)
     */
    public function __construct(array $modules, private readonly Closure $chosen)
    {
        foreach ($modules as $module) {
            if (isset($this->modules[$module->id()])) {
                throw new LogicException("Modulul „{$module->id()}” apare de două ori în config/modules.php.");
            }
            $this->modules[$module->id()] = $module;
        }
        foreach ($this->modules as $module) {
            foreach ($module->requires() as $required) {
                if (! isset($this->modules[$required])) {
                    throw new LogicException("Modulul „{$module->id()}” are nevoie de „{$required}”, care nu e în config/modules.php.");
                }
            }
            $this->assertNoCycle($module->id(), []);
        }
        $this->assertMenuIsUnambiguous();
    }

    /** @return list<Module> toate, în ordinea din config */
    public function all(): array
    {
        return array_values($this->modules);
    }

    public function get(string $id): Module
    {
        return $this->modules[$id] ?? throw new LogicException("Nu există modulul „{$id}”.");
    }

    public function isEnabled(string $id): bool
    {
        $module = $this->modules[$id] ?? null;
        if ($module === null) {
            return false;
        }
        if (! $module->optional()) {
            return true;
        }
        $chosen = ($this->chosen)();
        if ($chosen !== null && ! in_array($id, $chosen, true)) {
            return false;
        }

        return array_all($module->requires(), fn (string $required) => $this->isEnabled($required));
    }

    /** @return list<Module> cele pornite pentru firma curentă */
    public function enabled(): array
    {
        return array_values(array_filter($this->modules, fn (Module $m) => $this->isEnabled($m->id())));
    }

    /**
     * Paginile modulelor pornite, în ordinea navigării: pe secțiuni (în ordinea din
     * Area), iar în secțiune după locul fiecăreia.
     *
     * @return list<MenuItem>
     */
    public function menu(): array
    {
        $items = array_merge(...array_map(static fn (Module $m) => $m->menu(), $this->enabled()) ?: [[]]);
        $areas = array_flip(array_map(static fn (Area $a) => $a->value, Area::cases()));
        usort($items, static fn (MenuItem $a, MenuItem $b) => [$areas[$a->area->value], $a->order] <=> [$areas[$b->area->value], $b->order]);

        return $items;
    }

    /**
     * Sursele de căutare ale modulelor pornite (Ctrl K), în ordinea din config.
     *
     * @return list<class-string<SearchSource>>
     */
    public function searchSources(): array
    {
        return array_values(array_unique(array_merge(...array_map(static fn (Module $m) => $m->search(), $this->enabled()) ?: [[]])));
    }

    /**
     * Ce e de rezolvat, din modulele pornite, în ordinea din config.
     *
     * @return list<class-string<AttentionSource>>
     */
    public function attentionSources(): array
    {
        return array_values(array_unique(array_merge(...array_map(static fn (Module $m) => $m->attention(), $this->enabled()) ?: [[]])));
    }

    /**
     * Sursele de date sintetice ale modulelor pornite, în ordinea din config (un modul
     * vine după cele de care are nevoie).
     *
     * @return list<class-string<SyntheticSource>>
     */
    public function syntheticSources(): array
    {
        return array_values(array_unique(array_merge(...array_map(static fn (Module $m) => $m->synthetic(), $this->enabled()) ?: [[]])));
    }

    /** View-ul paginii principale: al primului modul pornit care are unul. */
    public function home(): ?string
    {
        foreach ($this->enabled() as $module) {
            if ($module->home() !== null) {
                return $module->home();
            }
        }

        return null;
    }

    /** @return list<string> furnizorii din bara de status ai modulelor pornite */
    public function statusProviders(): array
    {
        return array_values(array_unique(array_merge(...array_map(static fn (Module $m) => $m->statusBar(), $this->enabled()) ?: [[]])));
    }

    /**
     * Migrările din baza unei firme: schema comună de la început, apoi ale fiecărui
     * modul. Se rulează toate, pentru orice firmă: un modul oprit doar nu se vede.
     *
     * @return list<string>
     */
    public function migrationPaths(string $base): array
    {
        $paths = [$base];
        foreach ($this->modules as $module) {
            if (is_dir($module->path('migrations'))) {
                $paths[] = $module->path('migrations');
            }
        }

        return $paths;
    }

    /**
     * Două pagini nu pot avea aceeași adresă sau aceeași scurtătură, oricare ar fi
     * modulele pornite (altfel pornirea unui modul ar schimba ce deschide o scurtătură).
     */
    private function assertMenuIsUnambiguous(): void
    {
        $urls = $keys = [];
        foreach ($this->modules as $module) {
            foreach ($module->menu() as $item) {
                if (isset($urls[$item->url])) {
                    throw new LogicException("Adresa „{$item->url}” e în meniul a două module: „{$urls[$item->url]}” și „{$module->id()}”.");
                }
                $urls[$item->url] = $module->id();
                if ($item->key === null) {
                    continue;
                }
                if (isset($keys[$item->key])) {
                    throw new LogicException("Scurtătura „{$item->shortcut()}” e folosită de două pagini: „{$keys[$item->key]}” și „{$item->label}”.");
                }
                $keys[$item->key] = $item->label;
            }
        }
    }

    /** @param list<string> $seen */
    private function assertNoCycle(string $id, array $seen): void
    {
        if (in_array($id, $seen, true)) {
            throw new LogicException('Modulele au nevoie unul de altul în cerc: ' . implode(' → ', [...$seen, $id]) . '.');
        }
        foreach ($this->modules[$id]->requires() as $required) {
            $this->assertNoCycle($required, [...$seen, $id]);
        }
    }
}
