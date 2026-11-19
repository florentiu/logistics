<?php

namespace Tests\Support;

use Tms\Shared\Actor;
use Tms\Shared\CurrentUser;

/** Mereu același utilizator autentificat (în teste). */
final readonly class FixedUser implements CurrentUser
{
    public function __construct(private Actor $actor)
    {
    }

    public function actor(): Actor
    {
        return $this->actor;
    }
}
