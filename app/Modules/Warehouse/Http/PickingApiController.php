<?php

namespace App\Modules\Warehouse\Http;

use App\Http\Controllers\Controller;
use Closure;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Warehouse\InvalidStockMove;
use Tms\Warehouse\Pick;
use Tms\Warehouse\PickingService;

/**
 * POST /api/picks/prepare                                      listele pentru toate comenzile fără listă
 * POST /api/picks/refill                                       completează din stoc toate listele cu lipsuri
 * POST /api/picks/{id}/refill                                  completează din stoc lipsurile unei liste
 * POST /api/picks/{id}/pick   { picked: { poziție: cantitate } }  s-a cules (de pe raft în zona de expediere)
 * POST /api/picks/{id}/load                                    s-a încărcat (marfa iese din depozit)
 */
class PickingApiController extends Controller
{
    public function prepare(PickingService $picking): JsonResponse
    {
        return $this->json(['prepared' => $picking->prepareAll()]);
    }

    public function refillAll(PickingService $picking): JsonResponse
    {
        return $this->json(['refilled' => $picking->refillAll()]);
    }

    public function refill(PickingService $picking, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $picking->refill($id));
    }

    public function pick(Request $request, PickingService $picking, int $id): JsonResponse
    {
        $picked = [];
        $given  = $request->json('picked');
        foreach (is_array($given) ? $given : [] as $position => $quantity) {
            if (! is_numeric($quantity)) {
                return $this->json(['error' => 'Scrie cantitățile ca numere.'], 422);
            }
            $picked[(int) $position] = (float) $quantity;
        }

        return $this->attempt(static fn () => $picking->pick($id, $picked));
    }

    public function load(PickingService $picking, int $id): JsonResponse
    {
        return $this->attempt(static fn () => $picking->load($id));
    }

    /** @param Closure(): Pick $step */
    private function attempt(Closure $step): JsonResponse
    {
        try {
            $pick = $step();
        } catch (InvalidStockMove $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['pick' => ['id' => $pick->id, 'order' => $pick->orderNumber, 'status' => $pick->status->value, 'short' => $pick->isShort()]]);
    }
}
