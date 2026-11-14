<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use App\Libraries\DemoData;
use App\Libraries\ParcelLabels;
use App\Libraries\Planner;
use App\Libraries\Planning;
use CodeIgniter\HTTP\ResponseInterface;
use DateTimeImmutable;

/**
 * GET    /api/colete                 coletele din planul de azi, grupate pe transport
 * GET    /api/colete/{comanda}/{n}   câmpurile foii (valoarea de acum + cea automată)
 * PUT    /api/colete/{comanda}/{n}   salvează corecturile ({fields: {cheie: valoare}})
 * DELETE /api/colete/{comanda}/{n}   revine la datele automate
 */
class Colete extends BaseController
{
    private array $edited = [];

    public function index(): ResponseInterface
    {
        $plan         = (new Planning())->plan();
        $this->edited = array_flip(ParcelLabels::editedKeys());
        $groups       = [];

        foreach ($plan['vehicles'] as $v) {
            if ($v['orders']) {
                $groups[] = [
                    'id'     => "vehicle:{$v['id']}",
                    'method' => 'renania',
                    'title'  => "{$v['plate']} → {$v['destination']}",
                    'orders' => array_map($this->order(...), $v['orders']),
                ];
            }
        }

        foreach (['innoship', 'curier', 'neplanificat'] as $method) {
            $orders = array_values(array_filter($plan['orders'], static fn ($o) => $o['method'] === $method));
            if ($orders) {
                $groups[] = [
                    'id'     => $method,
                    'method' => $method,
                    'title'  => Planner::METHODS[$method],
                    'orders' => array_map($this->order(...), $orders),
                ];
            }
        }

        return $this->response->setJSON(['groups' => $groups]);
    }

    private function order(array $o): array
    {
        $parcels = [];
        foreach ($o['packages'] as $i => $package) {
            $product   = DemoData::productFor($package);
            $parcels[] = [
                'n'       => $i + 1,
                'code'    => sprintf('%s-%02d', $o['id'], $i + 1),
                'product' => $product['name'],
                'qty'     => $product['perBox'],
                'unit'    => $product['unit'] === 'PR' ? 'perechi' : 'buc.',
                'dims'    => "{$package['l']}×{$package['w']}×{$package['h']} cm",
                'kg'      => $package['kg'],
                'edited'  => isset($this->edited[$o['id']]) || isset($this->edited[sprintf('%s-%02d', $o['id'], $i + 1)]),
            ];
        }

        return [
            'id'      => $o['id'],
            'client'  => $o['client'],
            'city'    => $o['city'],
            'county'  => $o['county'],
            'stop'    => $o['stop'],
            'parcels' => $parcels,
        ];
    }

    public function show(string $order, int $n): ResponseInterface
    {
        $labels = new ParcelLabels();
        $date   = $this->date();
        $auto   = $labels->forOrder($order, $date, false)[$n - 1] ?? null;
        $now    = $labels->forOrder($order, $date)[$n - 1] ?? null;
        if (! $auto || ! $now) {
            return $this->response->setStatusCode(404)->setJSON(['error' => 'Coletul nu există.']);
        }

        $fields = [];
        foreach (ParcelLabels::FIELDS as $key => [$level, $label]) {
            $fields[] = [
                'key'    => $key,
                'level'  => $level,
                'label'  => $label,
                'value'  => (string) ParcelLabels::get($now, $key),
                'auto'   => (string) ParcelLabels::get($auto, $key),
            ];
        }

        return $this->response->setJSON([
            'code'   => $now['code'],
            'n'      => $n,
            'total'  => $now['total'],
            'fields' => $fields,
        ]);
    }

    public function update(string $order, int $n): ResponseInterface
    {
        [$values, $errors] = ParcelLabels::clean($this->request->getJSON(true)['fields'] ?? []);
        if ($errors) {
            return $this->response->setStatusCode(422)->setJSON(['error' => 'Verifică câmpurile marcate.', 'errors' => $errors]);
        }

        (new ParcelLabels())->save($order, $n, $this->date(), $values);

        return $this->show($order, $n);
    }

    public function reset(string $order, int $n): ResponseInterface
    {
        (new ParcelLabels())->reset($order, $n);

        return $this->show($order, $n);
    }

    private function date(): string
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $this->request->getGet('data'));

        return ($day ?: new DateTimeImmutable('tomorrow'))->format('Y-m-d');
    }
}
