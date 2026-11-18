<?php

namespace App\Infrastructure;

use Illuminate\Support\Facades\Http;
use Throwable;
use Tms\Routing\HttpClient;

/** Cereri HTTP prin clientul Laravel. */
final class LaravelHttpClient implements HttpClient
{
    /** @return array<string, mixed>|null */
    public function getJson(string $url): ?array
    {
        try {
            $response = Http::timeout(20)->connectTimeout(2)->get($url);

            return $response->status() === 200 ? $response->json() : null;
        } catch (Throwable) {
            return null;
        }
    }
}
