<?php

namespace App\Infrastructure;

use Illuminate\Support\Facades\Http;
use Throwable;
use Tms\Shared\HttpResponse;
use Tms\Shared\HttpTransport;

/** Cereri HTTP pentru integrări, prin clientul Laravel (în teste: Http::fake). */
final class LaravelHttpTransport implements HttpTransport
{
    public function send(string $method, string $url, array $headers = [], ?array $json = null): HttpResponse
    {
        try {
            $request  = Http::timeout(30)->connectTimeout(5)->withHeaders($headers);
            $response = $json !== null ? $request->asJson()->send($method, $url, ['json' => $json]) : $request->send($method, $url);

            return new HttpResponse($response->status(), $response->body(), (string) $response->header('Content-Type'));
        } catch (Throwable) {
            return new HttpResponse(0);
        }
    }
}
