<?php

namespace App\Controllers;

use CodeIgniter\Exceptions\PageNotFoundException;
use DateTimeImmutable;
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
class Etichete extends BaseController
{
    public function order(string $number): string
    {
        $labels = service('parcelLabels')->forOrder($number, $this->date());
        if (! $labels) {
            throw PageNotFoundException::forPageNotFound("Comanda {$number} nu există.");
        }

        return $this->render("Etichete {$number}", "Comanda {$number}", $labels);
    }

    public function trip(string $vehicleId): string
    {
        $trip = service('parcelLabels')->forTrip($vehicleId, $this->date());
        if (! $trip) {
            throw PageNotFoundException::forPageNotFound('Duba nu are cursă în planul de azi.');
        }

        $v = $trip['vehicle'];

        return $this->render("Etichete {$v['plate']}", "Cursa {$v['plate']} → {$v['destination']}", $trip['labels']);
    }

    public function parcel(string $number, int $n): string
    {
        $labels = service('parcelLabels')->forOrder($number, $this->date());
        $label  = $labels[$n - 1] ?? null;
        if (! $label) {
            throw PageNotFoundException::forPageNotFound("Coletul {$n} al comenzii {$number} nu există.");
        }

        return $this->render("Colet {$label['code']}", "Colet {$label['code']}", [$label], site_url("etichete/comanda/{$number}"));
    }

    /**
     * POST /colet/{nr}/{n}/previzualizare  {fields: {...}}
     * Foaia cu valorile din formular, fără să le salveze (previzualizare pe loc).
     */
    public function preview(string $number, int $n): string
    {
        $auto = service('parcelLabels')->forOrder($number, $this->date(), false)[$n - 1] ?? null;
        if (! $auto) {
            throw PageNotFoundException::forPageNotFound("Coletul {$n} al comenzii {$number} nu există.");
        }
        [$values] = ParcelLabels::clean($this->request->getJSON(true)['fields'] ?? []);

        return view('etichete/print', [
            'embed'   => true,
            'title'   => "Colet {$auto['code']}",
            'heading' => "Colet {$auto['code']}",
            'labels'  => [ParcelLabels::apply($auto, $values)],
            'format'  => 'a6',
            'allLink' => null,
            'query'   => ['data' => $this->date()],
        ]);
    }

    private function render(string $title, string $heading, array $labels, ?string $allLink = null): string
    {
        $format = $this->request->getGet('format') === 'a4' ? 'a4' : 'a6';

        return view('etichete/print', [
            'embed'   => $this->request->getGet('embed') === '1',
            'title'   => $title,
            'heading' => $heading,
            'labels'  => $labels,
            'format'  => $format,
            'allLink' => $allLink,
            'query'   => ['data' => $this->date()],
        ]);
    }

    private function date(): string
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $this->request->getGet('data'));

        return ($day ?: new DateTimeImmutable('tomorrow'))->format('Y-m-d');
    }
}
