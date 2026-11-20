<?php

namespace App\Attention;

use App\Modules\Modules;
use Illuminate\Contracts\Container\Container;

/**
 * Tot ce e de rezolvat acum, din modulele pornite pentru firmă: cele critice întâi,
 * apoi cele de azi, apoi cele de urmărit (în fiecare grupă, în ordinea modulelor).
 * Îl arată bara de sus (excepțiile) și panoul principal.
 */
final class AttentionCenter
{
    public function __construct(private readonly Modules $modules, private readonly Container $container)
    {
    }

    /** @return list<Attention> */
    public function items(): array
    {
        $items = [];
        foreach ($this->modules->attentionSources() as $class) {
            array_push($items, ...$this->container->make($class)->items());
        }
        usort($items, static fn (Attention $a, Attention $b) => $a->severity->rank() <=> $b->severity->rank()); // usort e stabil

        return $items;
    }

    /**
     * Câte sunt din fiecare gravitate.
     *
     * @param list<Attention> $items
     *
     * @return array<string, int> critical, warning, info
     */
    public static function counts(array $items): array
    {
        $counts = array_fill_keys(array_map(static fn (Severity $s) => $s->value, Severity::cases()), 0);
        foreach ($items as $item) {
            $counts[$item->severity->value]++;
        }

        return $counts;
    }
}
