<?php

namespace App\Http\Controllers;

use App\Infrastructure\OrderSearch;
use DateTimeImmutable;
use Illuminate\Http\RedirectResponse;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Demo\OrderSimulator;
use Tms\Geo\Locations;
use Tms\Planning\Planner;
use Tms\Planning\PlanService;
use Tms\Shared\Clock;

/** Comenzi: tabelul cu filtre și paginare, randat pe server. */
class OrdersController extends Controller
{
    private const PER_PAGE = [20, 50, 100];

    public function index(Request $request, PlanService $planning, OrderSearch $search, Clock $clock): View
    {
        $methods = Planner::METHODS + ['maine' => 'Pentru mâine'];

        $date    = $this->validDate($request->query('data')) ?? $clock->now()->format('Y-m-d');
        $text    = trim((string) $request->query('q'));
        $zone    = array_key_exists((string) $request->query('zona'), Locations::ZONES) ? (string) $request->query('zona') : '';
        $method  = array_key_exists((string) $request->query('metoda'), $methods) ? (string) $request->query('metoda') : '';
        $perPage = (int) $request->query('pe_pagina');
        $perPage = in_array($perPage, self::PER_PAGE, true) ? $perPage : self::PER_PAGE[0];

        // Metoda de transport nu e o coloană: o luăm din planificare (azi) sau din planurile confirmate
        $numbers = $method !== '' ? ($planning->numbersWithMethod($method) ?: ['']) : null;
        $query   = static fn () => $search->query($date, $text, $zone, $numbers);

        $orders = $query()->orderByDesc('received_at')->orderByDesc('id')
            ->paginate($perPage)->withQueryString()
            ->through(static fn ($row) => (array) $row);
        $totals = (array) $query()
            ->selectRaw('COUNT(*) AS orders, COALESCE(SUM(volume_m3), 0) AS m3, COALESCE(SUM(parcels), 0) AS parcels')
            ->first();

        $plan = $planning->plan();

        return view('comenzi.index', [
            'title'     => 'Comenzi',
            'orders'    => $orders,
            'transport' => $planning->transportFor(array_column($orders->items(), 'number')),
            'totals'    => $totals,
            'zones'     => Locations::ZONES,
            'methods'   => $methods,
            'perPages'  => self::PER_PAGE,
            'filters'   => ['data' => $date, 'q' => $text, 'zona' => $zone, 'metoda' => $method, 'pe_pagina' => $perPage],
            'schedule'  => ['cutoff' => $plan['settings']['cutoff'], 'planningEnd' => $plan['settings']['planningEnd']],
            'message'   => session('message'),
        ]);
    }

    /** Simulează o comandă primită acum (doar pentru demo). */
    public function simulate(OrderSimulator $simulator): RedirectResponse
    {
        ['order' => $order, 'transport' => $transport] = $simulator->simulate();

        $where = $transport['method'] === 'maine'
            ? 'a intrat după ora limită, merge în planul de mâine'
            : '→ ' . Planner::METHOD_ONE[$transport['method']];

        return redirect('comenzi')->with('message', "Comandă nouă {$order['number']} · {$order['client']}, {$order['city']} {$where}");
    }

    private function validDate(mixed $value): ?string
    {
        $date = is_string($value) ? DateTimeImmutable::createFromFormat('!Y-m-d', $value) : false;

        return $date ? $date->format('Y-m-d') : null;
    }
}
