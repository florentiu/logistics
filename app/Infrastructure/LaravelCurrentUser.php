<?php

namespace App\Infrastructure;

use App\Models\User;
use Illuminate\Contracts\Auth\Factory as Auth;
use Tms\Shared\Actor;
use Tms\Shared\CurrentUser;

/** Utilizatorul autentificat (sesiunea Laravel); fără el, de exemplu în consolă, sistemul. */
final class LaravelCurrentUser implements CurrentUser
{
    public function __construct(private readonly Auth $auth)
    {
    }

    public function actor(): Actor
    {
        $user = $this->auth->guard()->user();

        return $user instanceof User ? new Actor((int) $user->getAuthIdentifier(), (string) $user->name) : Actor::system();
    }
}
