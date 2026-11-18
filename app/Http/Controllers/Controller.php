<?php

namespace App\Http\Controllers;

use DateTimeImmutable;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Shared\Clock;

abstract class Controller
{
    /** JSON cu diacriticele și „/” lizibile (ca până acum). */
    protected function json(mixed $data, int $status = 200): JsonResponse
    {
        return response()->json($data, $status, [], JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
    }

    /** Ziua din ?date=Y-m-d (livrarea / transportul); implicit mâine. */
    protected function dayParam(Request $request): string
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $request->query('date'));

        return ($day ?: app(Clock::class)->now()->modify('tomorrow'))->format('Y-m-d');
    }
}
