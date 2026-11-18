<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use CodeIgniter\HTTP\ResponseInterface;
use Tms\Labels\ParcelLabels;

/**
 * GET    /api/colete                 coletele din planul de azi, grupate pe transport
 * GET    /api/colete/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
 * PUT    /api/colete/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
 * DELETE /api/colete/{comanda}/{n}   revine la datele automate
 *
 * ?data=Y-m-d ziua livrării (implicit mâine).
 */
class Colete extends BaseController
{
    public function index(): ResponseInterface
    {
        return $this->response->setJSON(['groups' => service('parcelLabels')->groups()]);
    }

    public function show(string $order, int $n): ResponseInterface
    {
        $fields = service('parcelLabels')->fields($order, $n, $this->dayParam());

        return $fields
            ? $this->response->setJSON($fields)
            : $this->response->setStatusCode(404)->setJSON(['error' => 'Coletul nu există.']);
    }

    public function update(string $order, int $n): ResponseInterface
    {
        [$values, $errors] = ParcelLabels::clean($this->request->getJSON(true)['fields'] ?? []);
        if ($errors) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică câmpurile marcate.', 'errors' => $errors]);
        }

        service('parcelLabels')->save($order, $n, $this->dayParam(), $values);

        return $this->show($order, $n);
    }

    public function reset(string $order, int $n): ResponseInterface
    {
        service('parcelLabels')->reset($order, $n);

        return $this->show($order, $n);
    }
}
