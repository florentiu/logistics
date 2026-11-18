<?php

namespace Tms\Labels;

/**
 * Corecturile de mână ale foilor. Cheia e comanda ("CMD-30337": se aplică
 * tuturor coletelor) sau coletul ("CMD-30337-03").
 */
interface LabelOverrideRepository
{
    /**
     * @param list<string> $keys
     *
     * @return array<string, array<string, string>> cheie → câmpurile corectate
     */
    public function find(array $keys): array;

    /** @param array<string, string> $fields */
    public function insert(string $key, array $fields, string $updatedAt): void;

    /** @param list<string> $keys */
    public function delete(array $keys): void;

    /** @return list<string> toate cheile cu corecturi */
    public function keys(): array;
}
