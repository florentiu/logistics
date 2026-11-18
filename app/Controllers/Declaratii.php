<?php

namespace App\Controllers;

use CodeIgniter\HTTP\ResponseInterface;
use Tms\ETransport\DeclarationException;
use Tms\ETransport\InvalidDeclaration;
use Tms\ETransport\TripNotFound;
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
        try {
            return $this->response->setJSON(service('tripDeclarations')->summary($vehicleId, $this->dayParam()));
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }
    }

    public function xml(string $vehicleId, string $orderNumber): ResponseInterface
    {
        try {
            $file = service('tripDeclarations')->declaration($vehicleId, $orderNumber, $this->dayParam());
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }

        return $this->response->download($file['name'], $file['xml'])->setContentType('application/xml');
    }

    public function zip(string $vehicleId): ResponseInterface
    {
        try {
            $archive = service('tripDeclarations')->archive($vehicleId, $this->dayParam(), $this->request->getGet('doar') === 'obligatorii');
        } catch (DeclarationException $e) {
            return $this->failure($e);
        }

        $path = tempnam(WRITEPATH . 'cache', 'etr');
        $zip  = new ZipArchive();
        $zip->open($path, ZipArchive::OVERWRITE);
        foreach ($archive['files'] as $name => $xml) {
            $zip->addFromString($name, $xml);
        }
        $zip->close();

        $content = file_get_contents($path);
        unlink($path);

        return $this->response->download($archive['name'], $content)->setContentType('application/zip');
    }

    /** Duba fără cursă: 404 JSON; declarație care nu trece de schemă: 422 text; restul: 404 text. */
    private function failure(DeclarationException $e): ResponseInterface
    {
        return match (true) {
            $e instanceof TripNotFound       => $this->response->setStatusCode(404)->setJSON(['error' => $e->getMessage()]),
            $e instanceof InvalidDeclaration => $this->response->setStatusCode(422)->setContentType('text/plain')->setBody($e->getMessage()),
            default                          => $this->response->setStatusCode(404)->setBody($e->getMessage()),
        };
    }
}
