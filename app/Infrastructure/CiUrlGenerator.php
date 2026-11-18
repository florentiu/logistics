<?php

namespace App\Infrastructure;

use Tms\Shared\UrlGenerator;

/** Adresele din aplicație, după baseURL-ul din CodeIgniter. */
final class CiUrlGenerator implements UrlGenerator
{
    public function to(string $path): string
    {
        return site_url($path);
    }
}
