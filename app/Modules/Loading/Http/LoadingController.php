<?php

namespace App\Modules\Loading\Http;

use App\Http\Controllers\Controller;
use DateTimeImmutable;
use Illuminate\Contracts\View\View;
use Illuminate\Http\Request;
use Tms\Loading\LoadingService;
use Tms\Planning\PlanRepository;

class LoadingController extends Controller
{
    /** Încărcăturile unui plan confirmat (?date=Y-m-d; implicit cel care se încarcă acum: ultimul confirmat). */
    public function index(Request $request, LoadingService $loading, PlanRepository $plans): View
    {
        $day  = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $request->query('date'));
        $date = $day ? $day->format('Y-m-d') : $loading->currentDay();

        return view('loading::index', [
            'title'     => 'Încărcare',
            'date'      => $date,
            'confirmed' => $date !== null ? $plans->confirmedAt($date) : null,
            'loads'     => $date !== null ? $loading->loads($date) : [],
        ]);
    }
}
