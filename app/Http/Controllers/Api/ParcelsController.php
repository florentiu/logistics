<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Tms\Labels\CorrectionForm;
use Tms\Labels\ParcelLabels;
use Tms\Labels\ParcelList;

/**
 * GET    /api/parcels                 coletele din planul de azi, grupate pe transport
 * GET    /api/parcels/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
 * PUT    /api/parcels/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
 * DELETE /api/parcels/{comanda}/{n}   revine la datele automate
 */
class ParcelsController extends Controller
{
    public function index(ParcelList $parcels): JsonResponse
    {
        return $this->json(['groups' => $parcels->groups()]);
    }

    public function show(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        $fields = $labels->fields($order, $n, $this->dayParam($request));

        return $fields ? $this->json($fields) : $this->json(['error' => 'Coletul nu există.'], 404);
    }

    public function update(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        $form = CorrectionForm::submit($request->json('fields') ?? []);
        if (! $form->isValid()) {
            return $this->json(['error' => 'Verifică câmpurile marcate.', 'errors' => $form->errors], 422);
        }
        $labels->save($order, $n, $this->dayParam($request), $form->values);

        return $this->show($request, $labels, $order, $n);
    }

    public function reset(Request $request, ParcelLabels $labels, string $order, int $n): JsonResponse
    {
        $labels->reset($order, $n, $this->dayParam($request));

        return $this->show($request, $labels, $order, $n);
    }
}
