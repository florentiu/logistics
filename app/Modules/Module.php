<?php

namespace App\Modules;

use App\Attention\AttentionSource;
use App\Search\SearchSource;
use App\Synthetic\SyntheticSource;
use Illuminate\Contracts\Foundation\Application;
use LogicException;
use ReflectionClass;

/**
 * Un modul al platformei: o funcție a produsului (comenzi, planificare, foi colete ...)
 * cu tot ce ține de ea în aplicație. Logica lui e în core/ (Tms\...), fără framework;
 * aici e partea de Laravel: legăturile, paginile și API-ul, meniul, căutarea, ce e de
 * rezolvat, tabelele, permisiunile, ce pune în bara de status și datele sintetice.
 *
 * Un modul nou: un folder app/Modules/<Nume> cu o clasă care extinde Module (și,
 * după nevoie, Http/, Infrastructure/, views/, migrations/), plus un rând în
 * config/modules.php. Restul aplicației nu se schimbă.
 */
abstract class Module
{
    /** Identificatorul: în alegerea firmei, în middleware („module:planning”) și la view-uri („planning::index”). */
    abstract public function id(): string;

    /** Numele, pentru oameni. */
    abstract public function title(): string;

    /** @return list<string> modulele fără de care nu poate fi pornit */
    public function requires(): array
    {
        return [];
    }

    /** Poate fi oprit pentru o firmă? (Platforma nu poate.) */
    public function optional(): bool
    {
        return true;
    }

    /**
     * Legăturile din container: interfața din core → implementarea. Se fac pentru
     * toate modulele, pornite sau nu, pentru că modulele se folosesc prin nucleu.
     */
    public function register(Application $app): void
    {
    }

    /** Paginile și API-ul. Sunt deja în grupul firmei, cu autentificare și cu verificarea că modulul e pornit. */
    public function routes(): void
    {
    }

    /**
     * Adresele chemate de alte sisteme (webhook-uri), fără sesiune și fără autentificare:
     * doar în grupul firmei și cu modulul pornit. Fiecare își verifică singur tokenul.
     */
    public function publicRoutes(): void
    {
    }

    /** @return list<MenuItem> paginile lui, fiecare în secțiunea ei (Area) */
    public function menu(): array
    {
        return [];
    }

    /**
     * Ce se poate căuta în el din căutarea aplicației (Ctrl K): clase din container.
     *
     * @return list<class-string<SearchSource>>
     */
    public function search(): array
    {
        return [];
    }

    /**
     * Ce e de rezolvat în el acum (excepțiile din bara de sus și panoul principal):
     * clase din container.
     *
     * @return list<class-string<AttentionSource>>
     */
    public function attention(): array
    {
        return [];
    }

    /**
     * Datele lui sintetice, pentru firma de dezvoltare (`php artisan tms:date-sintetice`):
     * clase din container care scriu doar în tabelele modulului.
     *
     * @return list<class-string<SyntheticSource>>
     */
    public function synthetic(): array
    {
        return [];
    }

    /** @return array<string, callable> permisiune → cine o are (Gate) */
    public function permissions(): array
    {
        return [];
    }

    /** @return list<string> furnizorii din bara de status (src/status/<nume>.js) */
    public function statusBar(): array
    {
        return [];
    }

    /** View-ul paginii principale (/), dacă modulul are unul. Îl folosește primul modul pornit care îl are. */
    public function home(): ?string
    {
        return null;
    }

    /** Un folder al modulului: views, migrations (sau folderul lui, fără argument). */
    public function path(string $sub = ''): string
    {
        $file = (new ReflectionClass($this))->getFileName();
        if ($file === false) {
            throw new LogicException('Modulul ' . static::class . ' nu are un fișier.');
        }

        return dirname($file) . ($sub !== '' ? '/' . $sub : '');
    }
}
