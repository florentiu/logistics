<?php

namespace Tms\Settings;

/** Setări salvate ca un singur document JSON (setările firmei, aspectul). */
interface SettingsRepository
{
    /**
     * Setările salvate; [] dacă nu s-a salvat nimic.
     *
     * @return array<string, mixed> setările salvate; [] dacă nu s-a salvat nimic
     */
    public function load(): array;

    /** @param array<string, mixed> $settings */
    public function save(array $settings): void;

    /** Revine la valorile implicite. */
    public function delete(): void;
}
