<?php

namespace Tms\Planning;

use Tms\Orders\Order;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Unde pleacă o comandă oarecare (pagina Comenzi, foile comenzilor care nu sunt
 * în planul de azi): din planul de azi, mâine, din planul confirmat al zilei ei
 * sau necunoscut. Doar citește; planul de azi îl primește de la cine îl are deja,
 * ca să nu se calculeze de două ori.
 */
final readonly class TransportLookup
{
    public function __construct(private PlanRepository $plans)
    {
    }

    /**
     * @param list<string> $numbers
     *
     * @return array<string, OrderTransport> câte unul pentru fiecare număr cerut
     */
    public function find(DayPlan $day, array $numbers): array
    {
        if (! $numbers) {
            return [];
        }
        $known = $this->today($day);

        $missing = array_values(array_diff($numbers, array_keys($known)));
        foreach ($missing ? $this->plans->confirmedTransport($missing) : [] as $number => $confirmed) {
            $method = Method::tryFrom($confirmed['method']);
            if ($method !== null) {
                $known[$number] = OrderTransport::by($method, $confirmed['reason']);
            }
        }

        $found = [];
        foreach ($numbers as $number) {
            $found[$number] = $known[$number] ?? OrderTransport::unknown();
        }

        return $found;
    }

    /**
     * Numerele comenzilor după filtrul din pagina Comenzi (OrderTransport::filters()):
     * o metodă (planul de azi și planurile confirmate) sau „mâine”.
     *
     * @return list<string>
     */
    public function numbersWith(DayPlan $day, string $filter): array
    {
        if ($filter === OrderTransport::TOMORROW) {
            return array_map(static fn (Order $o) => $o->number, $day->tomorrow);
        }
        $method = Method::tryFrom($filter);
        if ($method === null) {
            return [];
        }

        $live      = $day->plan->numbers($method);
        $liveIds   = array_map(static fn (PlannedOrder $o) => $o->order->number, $day->plan->orders);
        $confirmed = $this->plans->confirmedNumbersWithMethod($method->value);

        // pentru comenzile din planul de azi contează calculul de acum, nu confirmarea veche
        return array_values(array_unique([...$live, ...array_diff($confirmed, $liveIds)]));
    }

    /** @return array<string, OrderTransport> ce știm din ziua de azi: planul și ce trece pe mâine */
    private function today(DayPlan $day): array
    {
        $known = [];
        foreach ($day->plan->orders as $o) {
            $known[$o->order->number] = OrderTransport::by($o->method, $o->reason);
        }
        foreach ($day->tomorrow as $o) {
            $known[$o->number] = OrderTransport::tomorrow($day->settings->cutoff);
        }

        return $known;
    }
}
