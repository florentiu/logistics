<?php

namespace Tests\Support\InMemory;

use Tms\Settings\SettingsRepository;

final class InMemorySettings implements SettingsRepository
{
    private array $saved = [];

    public function load(): array
    {
        return $this->saved;
    }

    public function save(array $settings): void
    {
        $this->saved = $settings;
    }

    public function delete(): void
    {
        $this->saved = [];
    }
}
