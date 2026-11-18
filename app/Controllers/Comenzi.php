<?php

namespace App\Controllers;

use App\Libraries\Planning;
use App\Models\OrderModel;
use CodeIgniter\HTTP\RedirectResponse;
use DateTimeImmutable;
use Tms\Demo\DemoData;
use Tms\Geo\Locations;
use Tms\Planning\Planner;

class Comenzi extends BaseController
{
    private const PER_PAGE = [20, 50, 100];

    public function index(): string
    {
        $planning = new Planning();
        $planning->ensureDemoData();

        $methods = Planner::METHODS + ['maine' => 'Pentru mâine'];

        $date    = $this->validDate($this->request->getGet('data')) ?? date('Y-m-d');
        $search  = trim((string) $this->request->getGet('q'));
        $zone    = array_key_exists((string) $this->request->getGet('zona'), Locations::ZONES) ? (string) $this->request->getGet('zona') : '';
        $method  = array_key_exists((string) $this->request->getGet('metoda'), $methods) ? (string) $this->request->getGet('metoda') : '';
        $perPage = (int) $this->request->getGet('pe_pagina');
        $perPage = in_array($perPage, self::PER_PAGE, true) ? $perPage : self::PER_PAGE[0];

        // Metoda de transport nu e o coloană: o luăm din planificare (azi) sau din planurile confirmate
        $numbers = $method !== '' ? ($planning->numbersWithMethod($method) ?: ['']) : null;

        $filtered = static function () use ($date, $search, $zone, $numbers): OrderModel {
            $model = (new OrderModel())->filter($date, $search, $zone);
            if ($numbers !== null) {
                $model->whereIn('number', $numbers);
            }

            return $model;
        };

        $model  = $filtered();
        $orders = $model->orderBy('received_at', 'DESC')->orderBy('id', 'DESC')->paginate($perPage);
        $totals = $filtered()
            ->select('COUNT(*) AS orders, COALESCE(SUM(volume_m3), 0) AS m3, COALESCE(SUM(parcels), 0) AS parcels')
            ->first();

        $plan = $planning->plan();

        return view('comenzi/index', [
            'title'     => 'Comenzi',
            'orders'    => $orders,
            'transport' => $planning->transportFor(array_column($orders, 'number')),
            'pager'     => $model->pager,
            'totals'    => $totals,
            'zones'     => Locations::ZONES,
            'methods'   => $methods,
            'perPages'  => self::PER_PAGE,
            'filters'   => ['data' => $date, 'q' => $search, 'zona' => $zone, 'metoda' => $method, 'pe_pagina' => $perPage],
            'schedule'  => ['cutoff' => $plan['settings']['cutoff'], 'planningEnd' => $plan['settings']['planningEnd']],
            'message'   => session()->getFlashdata('message'),
        ]);
    }

    /** Simulează o comandă primită acum (doar pentru demo). */
    public function simulate(): RedirectResponse
    {
        $model = new OrderModel();
        mt_srand();
        $order           = DemoData::order(new DateTimeImmutable());
        $order['number'] = $model->nextNumber();
        $model->insert($order);

        $transport = (new Planning())->transportFor([$order['number']])[$order['number']];
        $where     = $transport['method'] === 'maine'
            ? 'a intrat după ora limită, merge în planul de mâine'
            : '→ ' . Planner::METHOD_ONE[$transport['method']];

        return redirect()->to(site_url('comenzi'))
            ->with('message', "Comandă nouă {$order['number']} · {$order['client']}, {$order['city']} {$where}");
    }

    private function validDate(mixed $value): ?string
    {
        $date = is_string($value) ? DateTimeImmutable::createFromFormat('!Y-m-d', $value) : false;

        return $date ? $date->format('Y-m-d') : null;
    }
}
