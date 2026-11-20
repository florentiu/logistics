<?php

namespace App\Modules\Warehouse\Http;

use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Warehouse\InvalidStockMove;
use Tms\Warehouse\WarehouseService;

/**
 * POST /api/stock/putaway              { product, quantity, location }  din recepție pe raft
 * POST /api/locations/{code}/block     { reason }                       raftul nu mai primește marfă
 * POST /api/locations/{code}/unblock
 */
class WarehouseApiController extends Controller
{
    public function putaway(Request $request, WarehouseService $warehouse): JsonResponse
    {
        $quantity = $request->json('quantity');
        if (! is_numeric($quantity)) {
            return $this->json(['error' => 'Scrie cantitatea ca număr.'], 422);
        }
        try {
            $move = $warehouse->putaway((string) $request->json('product'), (float) $quantity, strtoupper(trim((string) $request->json('location'))));
        } catch (InvalidStockMove $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['move' => ['product' => $move->productCode, 'quantity' => $move->quantity, 'unit' => $move->unit, 'to' => $move->to]]);
    }

    public function block(Request $request, WarehouseService $warehouse, string $code): JsonResponse
    {
        try {
            $location = $warehouse->block($code, (string) $request->json('reason'));
        } catch (InvalidStockMove $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['location' => ['code' => $location->code, 'blocked' => $location->blockedReason]]);
    }

    public function unblock(WarehouseService $warehouse, string $code): JsonResponse
    {
        try {
            $location = $warehouse->unblock($code);
        } catch (InvalidStockMove $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['location' => ['code' => $location->code, 'blocked' => null]]);
    }
}
