<?php

namespace Tms\Planning;

/** Setările salvate ale planificării (doar ce diferă de valorile implicite sau tot, după caz). */
interface SettingsRepository
{
    /** Setările salvate; [] dacă nu s-a salvat nimic. */
    public function load(): array;

    public function save(array $settings): void;

    /** Revine la valorile implicite. */
    public function delete(): void;
}
