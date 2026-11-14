<?php

namespace App\Controllers;

use App\Libraries\DemoData;
use App\Libraries\ETransport;
use App\Libraries\Planning;
use CodeIgniter\HTTP\ResponseInterface;
use DateTimeImmutable;
use ZipArchive;

/**
 * Declarațiile RO e-Transport pentru cursa unei dube (planul de azi).
 *
 * GET /etransport/{duba}/rezumat?data=Y-m-d         ce trebuie declarat (JSON)
 * GET /etransport/{duba}/xml/{comanda}?data=Y-m-d   declarația unei livrări (XML)
 * GET /etransport/{duba}/zip?data=Y-m-d[&doar=obligatorii]  toate declarațiile cursei
 *
 * data = ziua transportului (implicit mâine).
 */
class Declaratii extends BaseController
{
    public function summary(string $vehicleId): ResponseInterface
    {
        [$trip, $error] = $this->trip($vehicleId);
        if ($error) {
            return $error;
        }
        [$vehicle, $plan, $eTransport, $date] = $trip;

        $consignments = array_map(function (array $order) use ($eTransport, $vehicle, $date) {
            $errors = ETransport::validate($eTransport->xml($order, $vehicle, $date));

            return $eTransport->summary($order) + [
                'valid'  => ! $errors,
                'errors' => array_slice($errors, 0, 3),
                'file'   => ETransport::fileName($order, $vehicle, $date),
            ];
        }, $vehicle['orders']);

        return $this->response->setJSON([
            'vehicle'        => ['id' => $vehicle['id'], 'plate' => $vehicle['plate'], 'plateCode' => ETransport::plate($vehicle['plate']), 'destination' => $vehicle['destination']],
            'date'           => $date,
            'planConfirmed'  => $plan['confirmedAt'] !== null,
            'missingCompany' => $eTransport->missingCompanyData(),
            'limits'         => ['kg' => ETransport::LIMIT_KG, 'lei' => ETransport::LIMIT_LEI],
            'consignments'   => $consignments,
        ]);
    }

    public function xml(string $vehicleId, string $orderNumber): ResponseInterface
    {
        [$trip, $error] = $this->trip($vehicleId);
        if ($error) {
            return $error;
        }
        [$vehicle, , $eTransport, $date] = $trip;

        $order = current(array_filter($vehicle['orders'], static fn ($o) => $o['id'] === $orderNumber));
        if (! $order) {
            return $this->response->setStatusCode(404)->setBody("Comanda {$orderNumber} nu e pe cursa {$vehicle['plate']}.");
        }

        $xml    = $eTransport->xml($order, $vehicle, $date);
        $errors = ETransport::validate($xml);
        if ($errors) {
            return $this->invalid($eTransport, $errors);
        }

        return $this->response->download(ETransport::fileName($order, $vehicle, $date), $xml)->setContentType('application/xml');
    }

    public function zip(string $vehicleId): ResponseInterface
    {
        [$trip, $error] = $this->trip($vehicleId);
        if ($error) {
            return $error;
        }
        [$vehicle, , $eTransport, $date] = $trip;

        $onlyRequired = $this->request->getGet('doar') === 'obligatorii';
        $orders       = array_values(array_filter(
            $vehicle['orders'],
            static fn ($o) => ! $onlyRequired || $eTransport->summary($o)['required'],
        ));
        if (! $orders) {
            return $this->response->setStatusCode(404)->setBody('Nicio declarație de generat pentru cursa asta.');
        }

        // Întâi generăm și verificăm toate declarațiile, apoi facem arhiva
        $files = [];
        foreach ($orders as $order) {
            $xml    = $eTransport->xml($order, $vehicle, $date);
            $errors = ETransport::validate($xml);
            if ($errors) {
                return $this->invalid($eTransport, ["{$order['id']}: " . $errors[0]]);
            }
            $files[ETransport::fileName($order, $vehicle, $date)] = $xml;
        }

        $path = tempnam(WRITEPATH . 'cache', 'etr');
        $zip  = new ZipArchive();
        $zip->open($path, ZipArchive::OVERWRITE);
        foreach ($files as $name => $xml) {
            $zip->addFromString($name, $xml);
        }
        $zip->close();

        $content = file_get_contents($path);
        unlink($path);
        $name = "eTransport_{$date}_" . ETransport::plate($vehicle['plate']) . ($onlyRequired ? '_obligatorii' : '') . '.zip';

        return $this->response->download($name, $content)->setContentType('application/zip');
    }

    /**
     * Cursa dubei din planul de azi + generatorul + data transportului.
     *
     * @return array{0: array|null, 1: ResponseInterface|null}
     */
    private function trip(string $vehicleId): array
    {
        $date = (string) $this->request->getGet('data');
        $day  = DateTimeImmutable::createFromFormat('!Y-m-d', $date);
        $date = $day ? $day->format('Y-m-d') : (new DateTimeImmutable('tomorrow'))->format('Y-m-d');

        $plan    = (new Planning())->plan();
        $vehicle = current(array_filter($plan['vehicles'], static fn ($v) => $v['id'] === $vehicleId));
        if (! $vehicle || ! $vehicle['orders']) {
            return [null, $this->response->setStatusCode(404)->setJSON(['error' => 'Duba nu are cursă în planul de azi.'])];
        }

        $depot      = DemoData::city($plan['settings']['depot']) ?? DemoData::city('Vidrasău');
        $eTransport = new ETransport($plan['settings']['company'], $depot);

        return [[$vehicle, $plan, $eTransport, $date], null];
    }

    private function invalid(ETransport $eTransport, array $errors): ResponseInterface
    {
        $missing = $eTransport->missingCompanyData();
        $message = $missing
            ? 'Completează în Setări: ' . implode(', ', $missing) . '.'
            : "Declarația nu respectă schema ANAF:\n- " . implode("\n- ", $errors);

        return $this->response->setStatusCode(422)->setContentType('text/plain')->setBody($message);
    }
}
