<?php

namespace Tms\Shared;

/**
 * Cereri HTTP pentru integrări (transportatori, ERP): orice metodă, cu antete și
 * corp JSON. Implementarea e în aplicație; în teste, un server simulat.
 */
interface HttpTransport
{
    /**
     * Fără excepții: dacă serverul nu răspunde, răspunsul are status 0.
     *
     * @param array<string, string>     $headers
     * @param array<array-key, mixed>|null $json corpul cererii (JSON), sau null
     */
    public function send(string $method, string $url, array $headers = [], ?array $json = null): HttpResponse;
}
