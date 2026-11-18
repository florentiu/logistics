<?php

namespace Tms\Labels;

use DateTimeImmutable;

/**
 * Corecturile de mână ale foilor. Cheia e comanda („CMD-30337”: se aplică
 * tuturor coletelor) sau coletul („CMD-30337-03”).
 */
interface LabelOverrideRepository
{
    /**
     * @param list<string> $keys
     *
     * @return array<string, CorrectedFields> cheie → câmpurile corectate (doar cheile care au)
     */
    public function find(array $keys): array;

    public function insert(string $key, CorrectedFields $fields, DateTimeImmutable $at): void;

    /** @param list<string> $keys */
    public function delete(array $keys): void;

    /** @return list<string> toate cheile cu corecturi */
    public function keys(): array;
}
