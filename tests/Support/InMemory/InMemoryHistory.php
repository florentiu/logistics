<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tms\History\Entry;
use Tms\History\HistoryRepository;

final class InMemoryHistory implements HistoryRepository
{
    /** @var list<Entry> în ordinea în care s-au făcut */
    private array $entries = [];

    public function add(Entry $entry): void
    {
        $this->entries[] = $entry;
    }

    public function between(DateTimeImmutable $from, DateTimeImmutable $to, ?string $search = null): array
    {
        $search = mb_strtolower(trim((string) $search));
        $found  = array_filter(
            $this->entries,
            static fn (Entry $e) => $e->at >= $from && $e->at < $to
                && ($search === '' || str_contains(mb_strtolower($e->subject), $search)),
        );

        return array_reverse(array_values($found)); // cele mai noi întâi
    }

    /** @return list<Entry> tot istoricul, în ordinea acțiunilor */
    public function all(): array
    {
        return $this->entries;
    }
}
