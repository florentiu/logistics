<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use DomainException;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlanService;

/**
 * GET    /api/plan               planul de azi (propunere + mutări)
 * POST   /api/plan/mutari        {orders: ["CMD-30001"], target: "platforma" | "vehicle:v1" | null}
 * DELETE /api/plan/mutari        anulează toate mutările
 * POST   /api/plan/confirmare    confirmă planul de azi
 */
class PlanController extends Controller
{
    public function index(PlanService $planning): JsonResponse
    {
        return $this->json($planning->plan());
    }

    public function move(Request $request, PlanService $planning): JsonResponse
    {
        $orders = array_values(array_filter((array) ($request->json('orders') ?? []), 'is_string'));
        $target = $request->json('target');

        if (! $orders || ! $planning->isTarget($target)) {
            return $this->json(['error' => 'Comandă sau destinație necunoscută.'], 422);
        }
        // isTarget a verificat deja: un text gol înseamnă „înapoi la propunerea automată”
        $planning->move($orders, is_string($target) && $target !== '' ? MoveTarget::parse($target) : null);

        return $this->json($planning->plan());
    }

    public function clearMoves(PlanService $planning): JsonResponse
    {
        $planning->clearMoves();

        return $this->json($planning->plan());
    }

    public function confirm(PlanService $planning): JsonResponse
    {
        try {
            return $this->json($planning->confirm());
        } catch (DomainException $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }
    }
}
