<?php

namespace Tests\Support\InMemory;

use Tms\Labels\LabelOverrideRepository;

final class InMemoryLabelOverrides implements LabelOverrideRepository
{
    private array $rows = [];

    public function find(array $keys): array
    {
        return array_intersect_key($this->rows, array_flip($keys));
    }

    public function insert(string $key, array $fields, string $updatedAt): void
    {
        $this->rows[$key] = $fields;
    }

    public function delete(array $keys): void
    {
        $this->rows = array_diff_key($this->rows, array_flip($keys));
    }

    public function keys(): array
    {
        return array_keys($this->rows);
    }
}
