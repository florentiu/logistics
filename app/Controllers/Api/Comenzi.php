<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use App\Models\OrderModel;
use CodeIgniter\HTTP\ResponseInterface;
use DateTimeImmutable;

/**
 * GET /api/comenzi?de_la=2026-11-13 00:00:00&pana_la=2026-11-14 23:59:59
 * Toate comenzile primite în interval (pentru planificare, fără paginare).
 */
class Comenzi extends BaseController
{
    public function index(): ResponseInterface
    {
        $from = $this->validDateTime($this->request->getGet('de_la'));
        $to   = $this->validDateTime($this->request->getGet('pana_la'));

        if (! $from || ! $to) {
            return $this->response->setStatusCode(400)
                ->setJSON(['error' => 'Parametrii de_la și pana_la trebuie să fie de forma YYYY-MM-DD HH:MM:SS.']);
        }

        $model = new OrderModel();
        $model->ensureDemoData();

        $rows = $model->where('received_at >=', $from)
            ->where('received_at <=', $to)
            ->orderBy('received_at')
            ->findAll();

        return $this->response->setJSON(array_map(OrderModel::present(...), $rows));
    }

    private function validDateTime(mixed $value): ?string
    {
        $date = is_string($value) ? DateTimeImmutable::createFromFormat('Y-m-d H:i:s', $value) : false;

        return $date ? $date->format('Y-m-d H:i:s') : null;
    }
}
