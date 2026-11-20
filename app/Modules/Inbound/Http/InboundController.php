<?php

namespace App\Modules\Inbound\Http;

use App\Http\Controllers\Controller;
use App\Search\Search;
use DateTimeImmutable;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\ArrivalStatus;
use Tms\Inbound\InboundService;
use Tms\Shared\Clock;

/** Paginile Sosiri: lista zilei, rampele pe ore, recepția unei sosiri și neconformitățile. Randate pe server. */
class InboundController extends Controller
{
    /** Sosirile zilei (?date=Y-m-d, ?status=, ?q= aviz, furnizor sau număr auto), cu pasul următor al fiecăreia. */
    public function index(Request $request, ArrivalRepository $arrivals, InboundService $inbound, Clock $clock): View
    {
        $now    = $clock->now();
        $date   = $this->day($request, $now);
        $all    = $arrivals->ofDay($date);
        $status = ArrivalStatus::tryFrom((string) $request->query('status'));
        $text   = Search::normalize(trim((string) $request->query('q')));

        $shown = array_values(array_filter($all, static fn (Arrival $a) => ($status === null || $a->status === $status)
            && ($text === '' || str_contains(Search::normalize("{$a->number} {$a->supplier} {$a->plate}"), $text))));

        $counts = array_fill_keys(array_map(static fn (ArrivalStatus $s) => $s->value, ArrivalStatus::cases()), 0);
        foreach ($all as $arrival) {
            $counts[$arrival->status->value]++;
        }

        return view('inbound::index', [
            'title'    => 'Sosiri',
            'arrivals' => $shown,
            'total'    => count($all),
            'counts'   => $counts,
            'rules'    => $inbound->rules(),
            'now'      => $now,
            'filters'  => ['date' => $date, 'status' => $status->value ?? '', 'q' => trim((string) $request->query('q'))],
        ]);
    }

    /** Rampele zilei, pe ore: programările și ce se descarcă acum. */
    public function docks(Request $request, ArrivalRepository $arrivals, InboundService $inbound, Clock $clock): View
    {
        $now  = $clock->now();
        $date = $this->day($request, $now);
        $day  = array_values(array_filter($arrivals->ofDay($date), static fn (Arrival $a) => $a->status !== ArrivalStatus::Cancelled));

        // fereastra zilei: 06:00–20:00, lărgită (la ore întregi) dacă o programare iese din ea
        $start = (new DateTimeImmutable($date))->setTime(6, 0);
        $end   = (new DateTimeImmutable($date))->setTime(20, 0);
        foreach ($day as $arrival) {
            $start = min($start, $arrival->expectedAt->setTime((int) $arrival->expectedAt->format('G'), 0));
            $last  = $arrival->slotEnd();
            $end   = max($end, $last->format('i') === '00' ? $last : $last->setTime((int) $last->format('G') + 1, 0));
        }

        return view('inbound::docks', [
            'title'    => 'Rampe',
            'arrivals' => $day,
            'rules'    => $inbound->rules(),
            'start'    => $start,
            'end'      => $end,
            'now'      => $now,
            'date'     => $date,
        ]);
    }

    /** Recepția unei sosiri: cât a venit din fiecare produs și cât e deteriorat. */
    public function receive(ArrivalRepository $arrivals, int $id): View
    {
        $arrival = $arrivals->find($id) ?? abort(404);

        return view('inbound::receive', ['title' => "Recepție {$arrival->number}", 'arrival' => $arrival]);
    }

    /** Sosirile recepționate cu diferențe încă nelămurite. */
    public function issues(ArrivalRepository $arrivals): View
    {
        return view('inbound::issues', ['title' => 'Neconformități', 'arrivals' => $arrivals->withOpenIssues()]);
    }

    private function day(Request $request, DateTimeImmutable $now): string
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $request->query('date'));

        return ($day ?: $now)->format('Y-m-d');
    }
}
