<?php

namespace App\Modules\Loading\Http;

use App\Http\Controllers\Controller;
use DateTimeImmutable;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Loading\InvalidLoad;
use Tms\Loading\LoadingService;
use Tms\Warehouse\InvalidStockMove;

/**
 * POST /api/loads/load { date: Y-m-d, load: cheia }   s-a încărcat (comenzile ies din depozit)
 */
class LoadingApiController extends Controller
{
    public function load(Request $request, LoadingService $loading): JsonResponse
    {
        $date = (string) $request->json('date');
        $key  = (string) $request->json('load');
        if (DateTimeImmutable::createFromFormat('!Y-m-d', $date) === false || $key === '') {
            return $this->json(['error' => 'Alege planul (ziua) și încărcătura.'], 422);
        }
        try {
            $load = $loading->load($date, $key);
        } catch (InvalidLoad|InvalidStockMove $e) {
            return $this->json(['error' => $e->getMessage()], 422);
        }

        return $this->json(['load' => ['key' => $load->key, 'title' => $load->title, 'status' => $load->status()->value, 'orders' => count($load->orders), 'parcels' => $load->parcels()]]);
    }
}
