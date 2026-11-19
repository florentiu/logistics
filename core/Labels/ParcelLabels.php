<?php

namespace Tms\Labels;

use Tms\History\Action;
use Tms\History\History;
use Tms\Orders\OrderRepository;
use Tms\Planning\DayPlan;
use Tms\Planning\PlanService;
use Tms\Planning\TransportLookup;
use Tms\Planning\Trip;
use Tms\Transport\OrderTransport;

/**
 * Foile din tiplă ale unei comenzi sau ale unei curse, cu transportul din planul
 * de azi și corecturile de mână. Aici se alege doar contextul; foaia o completează
 * LabelFactory, iar corecturile le păstrează LabelCorrections. Fiecare corectură
 * rămâne în istoric: câmpurile schimbate, înainte → după.
 */
final class ParcelLabels
{
    private ?DayPlan $day = null;

    public function __construct(
        private readonly PlanService $planning,
        private readonly OrderRepository $orders,
        private readonly LabelFactory $factory,
        private readonly LabelCorrections $corrections,
        private readonly TransportLookup $transports,
        private readonly History $history,
    ) {
    }

    /**
     * Foile tuturor coletelor unei comenzi, cu corecturile salvate (null dacă nu există).
     *
     * @return list<ParcelLabel>|null
     */
    public function forOrder(string $number, string $date): ?array
    {
        $labels = $this->automatic($number, $date);

        return $labels !== null ? $this->corrections->applyTo($labels) : null;
    }

    /**
     * Foile tuturor coletelor unei curse, în ordinea opririlor.
     *
     * @return array{trip: Trip, labels: list<ParcelLabel>}|null
     */
    public function forTrip(string $vehicleId, string $date): ?array
    {
        $trip = $this->day()->plan->trip($vehicleId);
        if ($trip === null || $trip->isEmpty()) {
            return null;
        }

        $labels = [];
        foreach ($trip->stops as $stop) {
            $sheets = $this->factory->forOrder($stop->order, LabelTransport::onTrip($trip, $stop), $this->sender(), $date);
            array_push($labels, ...$this->corrections->applyTo($sheets));
        }

        return ['trip' => $trip, 'labels' => $labels];
    }

    /**
     * Câmpurile foii unui colet: valoarea de acum și cea automată (null dacă nu există).
     *
     * @return array{code: string, n: int, total: int, fields: list<array{key: string, level: string, label: string, value: string, auto: string}>}|null
     */
    public function fields(string $order, int $n, string $date): ?array
    {
        $sheets = $this->automatic($order, $date) ?? [];
        $auto   = $sheets[$n - 1] ?? null;
        if ($auto === null) {
            return null;
        }
        $now = $this->corrections->applyTo($sheets)[$n - 1];

        $fields = array_map(static fn (LabelField $field) => [
            'key'   => $field->value,
            'level' => $field->level()->value,
            'label' => $field->label(),
            'value' => (string) $now->get($field),
            'auto'  => (string) $auto->get($field),
        ], LabelField::cases());

        return ['code' => $now->code, 'n' => $n, 'total' => $now->total, 'fields' => $fields];
    }

    /**
     * Foaia unui colet cu valorile din formular, fără să le salveze (null dacă nu există).
     *
     * @param array<string, mixed> $input câmp → valoare, cum vine din formular
     */
    public function preview(string $order, int $n, string $date, array $input): ?ParcelLabel
    {
        return ($this->automatic($order, $date)[$n - 1] ?? null)?->with(CorrectionForm::submit($input)->values);
    }

    /**
     * Salvează corecturile unui colet (ce e la fel ca datele automate nu se salvează).
     *
     * @param array<string, mixed> $values câmp → valoare (vezi CorrectionForm)
     */
    public function save(string $order, int $n, string $date, array $values): void
    {
        $sheets = $this->automatic($order, $date) ?? [];
        $auto   = $sheets[$n - 1] ?? null;
        if ($auto === null) {
            return;
        }
        $before = $this->corrections->applyTo($sheets)[$n - 1];
        $this->corrections->save($auto, $values);
        $this->remember(Action::LabelCorrected, $before, $this->corrections->applyTo($sheets)[$n - 1]);
    }

    /** Șterge corecturile coletului și pe cele ale comenzii lui. */
    public function reset(string $order, int $n, string $date): void
    {
        $sheets = $this->automatic($order, $date) ?? [];
        $before = isset($sheets[$n - 1]) ? $this->corrections->applyTo($sheets)[$n - 1] : null;
        $this->corrections->reset($order, $n);
        if ($before !== null) {
            $this->remember(Action::LabelReset, $before, $sheets[$n - 1]);
        }
    }

    /** Pune în istoric câmpurile foii care s-au schimbat (nimic, dacă n-a schimbat nimic). */
    private function remember(Action $action, ParcelLabel $before, ParcelLabel $after): void
    {
        $fields = [];
        foreach (LabelField::cases() as $field) {
            $from = (string) $before->get($field);
            $to   = (string) $after->get($field);
            if ($from !== $to) {
                $fields[] = ['field' => $field->value, 'label' => $field->label(), 'level' => $field->level()->value, 'from' => $from, 'to' => $to];
            }
        }
        if ($fields) {
            $this->history->record($action, $after->code, ['fields' => $fields]);
        }
    }

    /** @return list<string> */
    public function editedKeys(): array
    {
        return $this->corrections->editedKeys();
    }

    /**
     * Foile completate automat, fără corecturi.
     *
     * @return list<ParcelLabel>|null
     */
    private function automatic(string $number, string $date): ?array
    {
        $order = $this->orders->find($number);

        return $order !== null ? $this->factory->forOrder($order, $this->transportOf($number), $this->sender(), $date) : null;
    }

    /** Transportul comenzii: din planul de azi sau, dacă nu e în el, mâine sau din planul confirmat. */
    private function transportOf(string $number): LabelTransport
    {
        $plan    = $this->day()->plan;
        $planned = $plan->order($number);
        if ($planned === null) {
            return new LabelTransport($this->transports->find($this->day(), [$number])[$number]);
        }
        $trip = $planned->vehicleId !== null ? $plan->trip($planned->vehicleId) : null;

        return new LabelTransport(OrderTransport::by($planned->method, $planned->reason), $planned->stop, $trip);
    }

    private function sender(): Sender
    {
        $settings = $this->day()->settings;

        return Sender::of($settings->company, $settings->depot);
    }

    /** Planul de azi, citit o dată pe cerere. */
    private function day(): DayPlan
    {
        return $this->day ??= $this->planning->plan();
    }
}
