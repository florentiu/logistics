<?php

namespace App\Modules\Labels\Http;

use App\Http\Controllers\Controller;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Labels\ParcelLabel;
use Tms\Labels\ParcelLabels;

/**
 * Foile din tiplă (câte una pe colet), gata de printat.
 *
 * /labels/order/{nr}          toate coletele unei comenzi
 * /labels/trip/{duba}          toate coletele unei curse, în ordinea opririlor
 * /labels/parcel/{nr}/{n}      un colet (aici duce codul QR)
 *
 * ?format=a6 (o foaie pe pagină, implicit) sau a4 (4 foi A6 pe o pagină A4)
 * ?date=Y-m-d ziua livrării (implicit mâine)
 */
class LabelsController extends Controller
{
    public function order(Request $request, ParcelLabels $labels, string $number): View
    {
        $sheets = $labels->forOrder($number, $this->dayParam($request));
        abort_if($sheets === null || $sheets === [], 404, "Comanda {$number} nu există.");

        return $this->render($request, "Etichete {$number}", "Comanda {$number}", $sheets);
    }

    public function trip(Request $request, ParcelLabels $labels, string $vehicleId): View
    {
        $sheets = $labels->forTrip($vehicleId, $this->dayParam($request));
        abort_if($sheets === null, 404, 'Duba nu are cursă în planul de azi.');
        $trip = $sheets['trip'];

        return $this->render($request, "Etichete {$trip->vehicle->plate}", "Cursa {$trip->vehicle->plate} → {$trip->destination}", $sheets['labels']);
    }

    public function parcel(Request $request, ParcelLabels $labels, string $number, int $n): View
    {
        $label = $labels->forOrder($number, $this->dayParam($request))[$n - 1] ?? null;
        abort_if($label === null, 404, "Coletul {$n} al comenzii {$number} nu există.");

        return $this->render($request, "Colet {$label->code}", "Colet {$label->code}", [$label], url("labels/order/{$number}"));
    }

    /** POST /labels/parcel/{nr}/{n}/preview {fields: {...}}: foaia cu valorile din formular, fără să le salveze. */
    public function preview(Request $request, ParcelLabels $labels, string $number, int $n): View
    {
        $label = $labels->preview($number, $n, $this->dayParam($request), $request->json('fields') ?? []);
        abort_if($label === null, 404, "Coletul {$n} al comenzii {$number} nu există.");

        return view('labels::print', [
            'embed'   => true,
            'title'   => "Colet {$label->code}",
            'heading' => "Colet {$label->code}",
            'labels'  => [$label],
            'format'  => 'a6',
            'allLink' => null,
            'query'   => ['date' => $this->dayParam($request)],
        ]);
    }

    /** @param list<ParcelLabel> $labels */
    private function render(Request $request, string $title, string $heading, array $labels, ?string $allLink = null): View
    {
        return view('labels::print', [
            'embed'   => $request->query('embed') === '1',
            'title'   => $title,
            'heading' => $heading,
            'labels'  => $labels,
            'format'  => $request->query('format') === 'a4' ? 'a4' : 'a6',
            'allLink' => $allLink,
            'query'   => ['date' => $this->dayParam($request)],
        ]);
    }
}
