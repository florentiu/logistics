<?php

namespace Tests\Support;

use Tms\Shared\HttpResponse;
use Tms\Shared\HttpTransport;

/**
 * Un server HTTP simulat: răspunde după metodă și o parte din adresă, și ține minte
 * fiecare cerere (metodă, adresă, antete, corp), ca testele să verifice ce s-a trimis.
 */
final class FakeHttp implements HttpTransport
{
    /** @var list<array{method: string, url: string, headers: array<string, string>, json: array<array-key, mixed>|null}> */
    public array $requests = [];

    /** @var list<array{0: string, 1: string, 2: HttpResponse}> metodă, bucată din adresă, răspuns */
    private array $routes = [];

    /** @param array<array-key, mixed>|string $body JSON (array) sau text */
    public function on(string $method, string $urlPart, int $status, array|string $body = '', string $contentType = 'application/json'): self
    {
        $this->routes[] = [$method, $urlPart, new HttpResponse($status, is_array($body) ? (string) json_encode($body) : $body, $contentType)];

        return $this;
    }

    public function send(string $method, string $url, array $headers = [], ?array $json = null): HttpResponse
    {
        $this->requests[] = ['method' => $method, 'url' => $url, 'headers' => $headers, 'json' => $json];
        foreach (array_reverse($this->routes) as [$m, $part, $response]) { // ultimul pus câștigă
            if ($m === $method && str_contains($url, $part)) {
                return $response;
            }
        }

        return new HttpResponse(0); // nimic pus pentru adresa asta: serverul „nu răspunde”
    }
}
