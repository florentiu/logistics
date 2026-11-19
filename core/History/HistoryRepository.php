<?php

namespace Tms\History;

use DateTimeImmutable;

/** Istoricul acțiunilor. Implementările păstrează numele utilizatorului de atunci. */
interface HistoryRepository
{
    public function add(Entry $entry): void;

    /**
     * Acțiunile din [$from, $to), cele mai noi întâi; o acțiune care nu se mai poate
     * citi (de exemplu una scoasă din aplicație) se lasă deoparte.
     *
     * @param ?string $search o parte din comandă, colet sau zi (fără să conteze literele mari)
     *
     * @return list<Entry>
     */
    public function between(DateTimeImmutable $from, DateTimeImmutable $to, ?string $search = null): array;
}
