<?php

namespace Tms\Shared;

/** Cine e autentificat acum (în aplicație, din sesiune; în teste, un utilizator fix). */
interface CurrentUser
{
    public function actor(): Actor;
}
