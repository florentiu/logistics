<?php

namespace Tms\Shared;

/** Cine face o acțiune: un utilizator al firmei sau sistemul (comenzi din consolă, joburi). */
final readonly class Actor
{
    /** @param ?int $id utilizatorul (null pentru sistem) */
    public function __construct(public ?int $id, public string $name)
    {
    }

    public static function system(): self
    {
        return new self(null, 'Sistem');
    }
}
