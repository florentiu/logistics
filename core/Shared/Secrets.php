<?php

namespace Tms\Shared;

/**
 * Secretele firmei (chei API, tokenuri): se păstrează criptate, separat de setări, și
 * nu se trimit niciodată înapoi în pagini.
 */
interface Secrets
{
    public function get(string $name): ?string;

    /** null șterge secretul. */
    public function set(string $name, ?string $value): void;
}
