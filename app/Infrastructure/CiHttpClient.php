<?php

namespace App\Infrastructure;

use Config\Services;
use Throwable;
use Tms\Routing\HttpClient;

/** Cereri HTTP prin CURLRequest din CodeIgniter. */
final class CiHttpClient implements HttpClient
{
    public function getJson(string $url): ?array
    {
        try {
            $response = Services::curlrequest(['timeout' => 20, 'connect_timeout' => 2, 'http_errors' => false], null, null, false)
                ->get($url);

            return $response->getStatusCode() === 200 ? json_decode($response->getBody(), true) : null;
        } catch (Throwable) {
            return null;
        }
    }
}
