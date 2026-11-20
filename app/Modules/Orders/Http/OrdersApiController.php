<?php

namespace App\Modules\Orders\Http;

use App\Http\Controllers\Controller;
use App\Modules\Orders\Infrastructure\OrderSearch;
use DateTimeImmutable;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

/**
 * GET /api/orders?from=2026-11-13 00:00:00&to=2026-11-14 23:59:59
 * Toate comenzile primite în interval (fără paginare).
 */
class OrdersApiController extends Controller
{
    public function index(Request $request): JsonResponse
    {
        $from = $this->validDateTime($request->query('from'));
        $to   = $this->validDateTime($request->query('to'));
        if (! $from || ! $to) {
            return $this->json(['error' => 'Parametrii from și to trebuie să fie de forma YYYY-MM-DD HH:MM:SS.'], 400);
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
