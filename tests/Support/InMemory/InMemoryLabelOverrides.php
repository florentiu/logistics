<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tms\Labels\CorrectedFields;
use Tms\Labels\LabelOverrideRepository;

final class InMemoryLabelOverrides implements LabelOverrideRepository
{
    /** @var array<string, CorrectedFields> */
    private array $rows = [];

    public function find(array $keys): array
    {
        return array_intersect_key($this->rows, array_flip($keys));
    }

    public function insert(string $key, CorrectedFields $fields, DateTimeImmutable $at): void
    {
        $this->rows[$key] = $fields;
    }

    public function delete(array $keys): void
    {
        $this->rows = array_diff_key($this->rows, array_flip($keys));
    }

    public function keys(): array
    {
        $keys = array_keys($this->rows);
        sort($keys);

        return $keys;
    }
}
