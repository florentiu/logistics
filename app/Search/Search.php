<?php

namespace App\Search;

use App\Modules\Modules;
use Illuminate\Contracts\Container\Container;
use Illuminate\Support\Str;

/**
 * Căutarea aplicației (Ctrl K): același text în sursele modulelor pornite pentru firmă.
 * Fiecare sursă e un grup. Grupurile în care un rezultat începe cu textul căutat (un
 * cod: comandă, AWB, număr auto) vin primele; altfel rămân în ordinea modulelor.
 */
final class Search
{
    /** Sub atâtea caractere nu căutăm (ar potrivi aproape orice). */
    public const MIN_LENGTH = 2;

    /** Cât din text păstrăm: un cod sau un nume, nu un paragraf. */
    public const MAX_LENGTH = 80;

    /** Câte rezultate pe sursă. */
    public const LIMIT = 5;

    public function __construct(private readonly Modules $modules, private readonly Container $container)
    {
    }

    /** @return list<SearchGroup> doar sursele cu rezultate */
    public function find(string $query): array
    {
        $query = self::clean($query);
        if (mb_strlen($query) < self::MIN_LENGTH) {
            return [];
        }

        $groups = [];
        foreach ($this->modules->searchSources() as $class) {
            $source = $this->container->make($class);
            $hits   = array_slice($source->find($query, self::LIMIT), 0, self::LIMIT);
            if ($hits !== []) {
                $groups[] = new SearchGroup($source->title(), $hits);
            }
        }
        usort($groups, static fn (SearchGroup $a, SearchGroup $b) => $b->startsWith($query) <=> $a->startsWith($query)); // usort e stabil

        return $groups;
    }

    /** Textul căutat: fără spații în plus, cel mult MAX_LENGTH caractere. */
    public static function clean(string $query): string
    {
        return mb_substr(trim((string) preg_replace('/\s+/u', ' ', $query)), 0, self::MAX_LENGTH);
    }

    /**
     * Forma în care se compară: litere mici, fără diacritice, fără spații și cratime
     * („B 01-TMS” și „b01tms” sunt același număr auto).
     */
    public static function normalize(string $text): string
    {
        return (string) preg_replace('/[\s\-]+/u', '', Str::lower(Str::ascii($text)));
    }
}
