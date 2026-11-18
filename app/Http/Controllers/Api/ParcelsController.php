<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Labels\ParcelLabels;

/**
 * GET    /api/colete                 coletele din planul de azi, grupate pe transport
 * GET    /api/colete/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
 * PUT    /api/colete/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
 * DELETE /api/colete/{comanda}/{n}   revine la datele automate
 */
class ParcelsController extends Controller
{
    public function index(ParcelLabels $labels): JsonResponse
    {
        return $this->json(['groups' => $labels->groups()]);
    }

    public function show(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        $fields = $labels->fields($order, $n, $this->dayParam($request));

        return $fields ? $this->json($fields) : $this->json(['error' => 'Coletul nu există.'], 404);
    }

    public function update(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        [$values, $errors] = ParcelLabels::clean($request->json('fields') ?? []);
        if ($errors) {
            return $this->json(['error' => 'Verifică câmpurile marcate.', 'errors' => $errors], 422);
        }
        $labels->save($order, $n, $this->dayParam($request), $values);

        return $this->show($request, $labels, $order, $n);
    }

    public function reset(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        $labels->reset($order, $n);

        return $this->show($request, $labels, $order, $n);
    }
}
