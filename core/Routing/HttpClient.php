<?php

namespace Tms\Routing;

/** Cereri HTTP simple către serverul de rutare. */
interface HttpClient
{
    /**
     * Răspunsul JSON decodat, sau null dacă serverul nu răspunde / nu dă 200.
     *
     * @return array<string, mixed>|null
     */
    public function getJson(string $url): ?array;
}
