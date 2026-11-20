<?php

namespace App\Search;

use JsonSerializable;

/**
 * Un rezultat al căutării: codul sau numele lui (titlul), un rând de detalii, o notă
 * scurtă în dreapta (data, starea) și pagina care îl arată, relativ la aplicație
 * („orders?date=2026-11-12&q=CMD-30017”).
 */
final readonly class SearchHit implements JsonSerializable
{
    public function __construct(
        public string $title,
        public string $url,
        public string $detail = '',
        public string $hint = '',
    ) {
    }

    /** @return array{title: string, detail: string, hint: string, url: string} */
    public function jsonSerialize(): array
    {
        return ['title' => $this->title, 'detail' => $this->detail, 'hint' => $this->hint, 'url' => $this->url];
    }
}
