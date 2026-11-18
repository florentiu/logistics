<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Infrastructure\OrderSearch;
use DateTimeImmutable;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

/**
 * GET /api/comenzi?de_la=2026-11-13 00:00:00&pana_la=2026-11-14 23:59:59
 * Toate comenzile primite în interval (fără paginare).
 */
class OrdersController extends Controller
{
    public function index(Request $request): JsonResponse
    {
        $from = $this->validDateTime($request->query('de_la'));
        $to   = $this->validDateTime($request->query('pana_la'));
        if (! $from || ! $to) {
            return $this->json(['error' => 'Parametrii de_la și pana_la trebuie să fie de forma YYYY-MM-DD HH:MM:SS.'], 400);
        }

        $rows = DB::table('orders')->where('received_at', '>=', $from)->where('received_at', '<=', $to)
            ->orderBy('received_at')->orderBy('id')->get();

        return $this->json($rows->map(static fn ($row) => OrderSearch::present((array) $row))->all());
    }

    private function validDateTime(mixed $value): ?string
    {
        $date = is_string($value) ? DateTimeImmutable::createFromFormat('Y-m-d H:i:s', $value) : false;

        return $date ? $date->format('Y-m-d H:i:s') : null;
    }
}
