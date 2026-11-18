<?php

namespace App\Http\Controllers;

use App\Infrastructure\OrderSearch;
use DateTimeImmutable;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Geo\Locations;
use Tms\Planning\PlanService;
use Tms\Planning\TransportLookup;
use Tms\Shared\Clock;
use Tms\Transport\OrderTransport;

/** Comenzi: tabelul cu filtre și paginare, randat pe server. */
class OrdersController extends Controller
{
    private const PER_PAGE = [20, 50, 100];

    public function index(Request $request, PlanService $planning, TransportLookup $transports, OrderSearch $search, Clock $clock): View
    {
        $methods = OrderTransport::filters();

        $date    = $this->validDate($request->query('data')) ?? $clock->now()->format('Y-m-d');
        $text    = trim((string) $request->query('q'));
        $zone    = array_key_exists((string) $request->query('zona'), Locations::ZONES) ? (string) $request->query('zona') : '';
        $method  = array_key_exists((string) $request->query('metoda'), $methods) ? (string) $request->query('metoda') : '';
        $perPage = (int) $request->query('pe_pagina');
        $perPage = in_array($perPage, self::PER_PAGE, true) ? $perPage : self::PER_PAGE[0];

        // Metoda de transport nu e o coloană: o luăm din planificare (azi) sau din planurile confirmate
        $day     = $planning->plan();
        $numbers = $method !== '' ? ($transports->numbersWith($day, $method) ?: ['']) : null;
        $query   = static fn () => $search->query($date, $text, $zone, $numbers);

        $orders = $query()->orderByDesc('received_at')->orderByDesc('id')
            ->paginate($perPage)->withQueryString()
            ->through(static fn ($row) => (array) $row);
        $totals = (array) $query()
            ->selectRaw('COUNT(*) AS orders, COALESCE(SUM(volume_m3), 0) AS m3, COALESCE(SUM(parcels), 0) AS parcels')
            ->first();

        $settings = $day->settings;

        return view('comenzi.index', [
            'title'     => 'Comenzi',
            'orders'    => $orders,
            'transport' => $transports->find($day, array_column($orders->items(), 'number')),
            'totals'    => $totals,
            'zones'     => Locations::ZONES,
            'methods'   => $methods,
            'perPages'  => self::PER_PAGE,
            'filters'   => ['data' => $date, 'q' => $text, 'zona' => $zone, 'metoda' => $method, 'pe_pagina' => $perPage],
            'schedule'  => ['cutoff' => $settings->cutoff, 'planningEnd' => $settings->planningEnd],
        ]);
    }

    private function validDate(mixed $value): ?string
    {
        $date = is_string($value) ? DateTimeImmutable::createFromFormat('!Y-m-d', $value) : false;

        return $date ? $date->format('Y-m-d') : null;
    }
}
