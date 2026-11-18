<?php

namespace App\Http\Controllers;

use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Labels\ParcelLabel;
use Tms\Labels\ParcelLabels;

/**
 * Foile din tiplă (câte una pe colet), gata de printat.
 *
 * /etichete/comanda/{nr}       toate coletele unei comenzi
 * /etichete/cursa/{duba}       toate coletele unei curse, în ordinea opririlor
 * /colet/{nr}/{n}              un colet (aici duce codul QR)
 *
 * ?format=a6 (o foaie pe pagină, implicit) sau a4 (4 foi A6 pe o pagină A4)
 * ?data=Y-m-d ziua livrării (implicit mâine)
 */
class LabelsController extends Controller
{
    public function order(Request $request, ParcelLabels $labels, string $number): View
    {
        $sheets = $labels->forOrder($number, $this->dayParam($request));
        abort_unless($sheets, 404, "Comanda {$number} nu există.");

        return $this->render($request, "Etichete {$number}", "Comanda {$number}", $sheets);
    }

    public function trip(Request $request, ParcelLabels $labels, string $vehicleId): View
    {
        $sheets = $labels->forTrip($vehicleId, $this->dayParam($request));
        abort_unless($sheets, 404, 'Duba nu are cursă în planul de azi.');
        $trip = $sheets['trip'];

        return $this->render($request, "Etichete {$trip->vehicle->plate}", "Cursa {$trip->vehicle->plate} → {$trip->destination}", $sheets['labels']);
    }

    public function parcel(Request $request, ParcelLabels $labels, string $number, int $n): View
    {
        $label = $labels->forOrder($number, $this->dayParam($request))[$n - 1] ?? null;
        abort_unless($label, 404, "Coletul {$n} al comenzii {$number} nu există.");

        return $this->render($request, "Colet {$label->code()}", "Colet {$label->code()}", [$label], url("etichete/comanda/{$number}"));
    }

    /** POST /colet/{nr}/{n}/previzualizare {fields: {...}}: foaia cu valorile din formular, fără să le salveze. */
    public function preview(Request $request, ParcelLabels $labels, string $number, int $n): View
    {
        $label = $labels->preview($number, $n, $this->dayParam($request), $request->json('fields') ?? []);
        abort_unless($label, 404, "Coletul {$n} al comenzii {$number} nu există.");

        return view('etichete.print', [
            'embed'   => true,
            'title'   => "Colet {$label->code()}",
            'heading' => "Colet {$label->code()}",
            'labels'  => [$label->toArray()],
            'format'  => 'a6',
            'allLink' => null,
            'query'   => ['data' => $this->dayParam($request)],
        ]);
    }

    /** @param list<ParcelLabel> $labels */
    private function render(Request $request, string $title, string $heading, array $labels, ?string $allLink = null): View
    {
        return view('etichete.print', [
            'embed'   => $request->query('embed') === '1',
            'title'   => $title,
            'heading' => $heading,
            'labels'  => array_map(static fn (ParcelLabel $l) => $l->toArray(), $labels),
            'format'  => $request->query('format') === 'a4' ? 'a4' : 'a6',
            'allLink' => $allLink,
            'query'   => ['data' => $this->dayParam($request)],
        ]);
    }
}
