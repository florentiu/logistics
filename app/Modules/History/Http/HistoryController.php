<?php

namespace App\Modules\History\Http;

use App\Http\Controllers\Controller;
use DateTimeImmutable;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\History\History;
use Tms\Shared\Clock;

/** Istoric: cine a mutat, a confirmat și a corectat într-o zi (?date=Y-m-d, ?q=comandă sau colet). */
class HistoryController extends Controller
{
    public function index(Request $request, History $history, Clock $clock): View
    {
        $day  = DateTimeImmutable::createFromFormat('!Y-m-d', (string) $request->query('date')) ?: $clock->now();
        $text = trim((string) $request->query('q'));

        return view('history::index', [
            'title'   => 'Istoric',
            'entries' => $history->ofDay($day, $text),
            'filters' => ['date' => $day->format('Y-m-d'), 'q' => $text],
        ]);
    }
}
