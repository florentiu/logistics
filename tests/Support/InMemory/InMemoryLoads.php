<?php

namespace Tests\Support\InMemory;

use Tms\Loading\Loaded;
use Tms\Loading\LoadRepository;

final class InMemoryLoads implements LoadRepository
{
    /** @var array<string, array<string, Loaded>> zi → cheie → încărcătura */
    private array $loaded = [];

    public function on(string $planDate): array
    {
        return $this->loaded[$planDate] ?? [];
    }

    public function save(Loaded $loaded): void
    {
        $this->loaded[$loaded->planDate][$loaded->key] = $loaded;
    }
}
