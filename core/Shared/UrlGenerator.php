<?php

namespace Tms\Shared;

/** Adresa completă a unei pagini din aplicație (de ex. pentru codurile QR). */
interface UrlGenerator
{
    public function to(string $path): string;
}
