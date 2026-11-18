<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use CodeIgniter\HTTP\ResponseInterface;
use DomainException;

/**
 * GET    /api/plan               planul de azi (propunere + mutări)
 * POST   /api/plan/mutari        {orders: ["CMD-30001"], target: "platforma" | "vehicle:v1" | null}
 * DELETE /api/plan/mutari        anulează toate mutările
 * POST   /api/plan/confirmare    confirmă planul de azi
 */
class Plan extends BaseController
{
    public function index(): ResponseInterface
    {
        return $this->response->setJSON(service('planService')->plan());
    }

    public function move(): ResponseInterface
    {
        $body     = $this->request->getJSON(true) ?? [];
        $orders   = array_values(array_filter((array) ($body['orders'] ?? []), 'is_string'));
        $target   = $body['target'] ?? null;
        $planning = service('planService');

        if (! $orders || ! $planning->isTarget($target)) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Comandă sau destinație necunoscută.']);
        }

        $planning->move($orders, $target ?: null);

        return $this->response->setJSON($planning->plan());
    }

    public function clearMoves(): ResponseInterface
    {
        $planning = service('planService');
        $planning->clearMoves();

        return $this->response->setJSON($planning->plan());
    }

    public function confirm(): ResponseInterface
    {
        try {
            return $this->response->setJSON(service('planService')->confirm());
        } catch (DomainException $e) {
            return $this->response->setStatusCode(422)->setJSON(['error' => $e->getMessage()]);
        }
    }
}
