<?php

namespace Tms\Shared;

/** Răspunsul unei cereri HTTP: statusul (0 = serverul nu a răspuns), corpul și tipul lui. */
final readonly class HttpResponse
{
    public function __construct(public int $status, public string $body = '', public string $contentType = '')
    {
    }

    public function ok(): bool
    {
        return $this->status >= 200 && $this->status < 300;
    }

    /** Corpul ca JSON (array), sau null dacă nu e JSON. */
    public function json(): mixed
    {
        return json_decode($this->body, true);
    }
}
