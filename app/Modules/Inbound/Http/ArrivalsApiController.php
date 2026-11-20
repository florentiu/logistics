<?php

namespace App\Modules\Inbound\Http;

use App\Http\Controllers\Controller;
use Closure;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalNotFound;
use Tms\Inbound\InboundService;
use Tms\Inbound\InvalidArrivalStep;

/**
 * Pașii unei sosiri, din paginile Sosiri și Recepție:
 *
 * POST /api/arrivals/{id}/check-in  { plate }       camionul la poartă
 * POST /api/arrivals/{id}/dock      { dock }        la rampă, începe descărcarea
 * POST /api/arrivals/{id}/receive   { lines: { cod: { received, damaged } } }
 * POST /api/arrivals/{id}/depart                    camionul a plecat
 * POST /api/arrivals/{id}/cancel                    avizul nu mai vine
 * POST /api/arrivals/{id}/resolve   { note }        diferențele sunt lămurite
 */
class ArrivalsApiController extends Controller
{
    public function checkIn(Request $request, InboundService $inbound, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $inbound->checkIn($id, (string) $request->json('plate')));
    }

    public function dock(Request $request, InboundService $inbound, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $inbound->dock($id, (int) $request->json('dock')));
    }

    public function receive(Request $request, InboundService $inbound, int $id): JsonResponse
    {
        $lines  = $request->json('lines');
        $counts = [];
        foreach (is_array($lines) ? $lines : [] as $code => $count) {
            $received = is_array($count) ? ($count['received'] ?? null) : null;
            $damaged  = is_array($count) ? ($count['damaged'] ?? 0) : null;
            if (! is_numeric($received) || ! is_numeric($damaged)) {
                return $this->json(['error' => 'Scrie cantitățile ca numere.'], 422);
            }
            $counts[(string) $code] = ['received' => (float) $received, 'damaged' => (float) $damaged];
        }

        return $this->attempt(static fn () => $inbound->receive($id, $counts));
    }

    public function depart(InboundService $inbound, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $inbound->depart($id));
    }

    public function cancel(InboundService $inbound, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $inbound->cancel($id));
    }

    public function resolve(Request $request, InboundService $inbound, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $inbound->resolve($id, (string) $request->json('note')));
    }

    /** @param Closure(): Arrival $step */
    private function attempt(Closure $step): JsonResponse
    {
        try {
            $arrival = $step();
        } catch (ArrivalNotFound $e) {
            return $this->json(['error' => $e->getMessage()], 404);
        } catch (InvalidArrivalStep $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['arrival' => [
            'id'     => $arrival->id,
            'number' => $arrival->number,
            'status' => $arrival->status->value,
            'title'  => $arrival->status->title(),
            'dock'   => $arrival->dock,
            'plate'  => $arrival->plate,
            'issues' => count($arrival->issues()),
        ]]);
    }
}
