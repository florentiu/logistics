<?php

namespace App\Infrastructure;

use Tms\Shared\UrlGenerator;

/** Adresele din aplicație, pe domeniul firmei curente. */
final class LaravelUrlGenerator implements UrlGenerator
{
    public function to(string $path): string
    {
        return url($path);
    }
}
