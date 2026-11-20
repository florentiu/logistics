<?php

namespace App\Attention;

use JsonSerializable;

/**
 * Un lucru de rezolvat, din datele reale ale unui modul: ce e („3 comenzi
 * neplanificate”), de ce contează sau ce urmează, cât de urgent e și pagina unde se
 * rezolvă (relativ la aplicație, „planning”). Cheia („planning.unplanned”) rămâne
 * aceeași de la o citire la alta.
 */
final readonly class Attention implements JsonSerializable
{
    public function __construct(
        public string $key,
        public Severity $severity,
        public string $title,
        public string $detail,
        public string $url,
    ) {
    }

    /** @return array{key: string, severity: string, severityTitle: string, title: string, detail: string, url: string} */
    public function jsonSerialize(): array
    {
        return [
            'key'           => $this->key,
            'severity'      => $this->severity->value,
            'severityTitle' => $this->severity->title(),
            'title'         => $this->title,
            'detail'        => $this->detail,
            'url'           => $this->url,
        ];
    }
}
