<?php

namespace App\Infrastructure;

/** Rândurile din query builder (obiecte) ca array-uri, forma pe care o folosește nucleul. */
final class Rows
{
    /** @return list<array<string, mixed>> */
    public static function all(iterable $rows): array
    {
        $out = [];
        foreach ($rows as $row) {
            $out[] = (array) $row;
        }

        return $out;
    }

    public static function one(?object $row): ?array
    {
        return $row === null ? null : (array) $row;
    }
}
