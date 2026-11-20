<?php

namespace Tms\Inbound;

use Tms\History\Action;
use Tms\History\History;
use Tms\Shared\Clock;

/**
 * Ce se face cu sosirile: poarta, rampa, recepția, plecarea, anularea și lămurirea
 * diferențelor. Fiecare pas intră în istoricul firmei (cine, când, ce); la recepție
 * află și modulele înscrise (ReceiptObserver).
 */
final readonly class InboundService
{
    public function __construct(
        private ArrivalRepository $arrivals,
        private History $history,
        private Clock $clock,
        private InboundRules $rules,
        /** @var iterable<ReceiptObserver> cine află când se recepționează o sosire (modulele înscrise) */
        private iterable $observers = [],
    ) {
    }

    public function rules(): InboundRules
    {
        return $this->rules;
    }

    public function checkIn(int $id, string $plate): Arrival
    {
        $arrival = $this->arrivals->save($this->get($id)->checkIn($plate, $this->clock->now()));
        $this->history->record(Action::ArrivalCheckedIn, $arrival->number, ['plate' => $arrival->plate, 'supplier' => $arrival->supplier]);

        return $arrival;
    }

    public function dock(int $id, int $dock): Arrival
    {
        if (! in_array($dock, $this->rules->dockNumbers(), true)) {
            throw new InvalidArrivalStep("Depozitul are rampele 1–{$this->rules->docks}.");
        }
        $busy = $this->arrivals->unloadingAt($dock);
        if ($busy !== null && $busy->id !== $id) {
            throw new InvalidArrivalStep("La rampa {$dock} se descarcă {$busy->number} ({$busy->supplier}). Alege altă rampă.");
        }

        $arrival = $this->arrivals->save($this->get($id)->dockAt($dock, $this->clock->now()));
        $this->history->record(Action::ArrivalDocked, $arrival->number, ['dock' => $dock, 'plate' => $arrival->plate]);

        return $arrival;
    }

    /** @param array<string, array{received: float, damaged: float}> $counts cod produs → cantități */
    public function receive(int $id, array $counts): Arrival
    {
        $arrival = $this->arrivals->save($this->get($id)->receive($counts, $this->clock->now()));
        $this->history->record(Action::ArrivalReceived, $arrival->number, [
            'lines'  => count($arrival->lines),
            'issues' => array_map(static fn (ArrivalLine $l) => "{$l->name}: {$l->issue()}", $arrival->issues()),
        ]);
        foreach ($this->observers as $observer) {
            $observer->received($arrival);
        }

        return $arrival;
    }

    public function depart(int $id): Arrival
    {
        $arrival = $this->arrivals->save($this->get($id)->depart($this->clock->now()));
        $this->history->record(Action::ArrivalDeparted, $arrival->number, ['plate' => $arrival->plate]);

        return $arrival;
    }

    public function cancel(int $id): Arrival
    {
        $arrival = $this->arrivals->save($this->get($id)->cancel());
        $this->history->record(Action::ArrivalCancelled, $arrival->number, ['supplier' => $arrival->supplier]);

        return $arrival;
    }

    public function resolve(int $id, string $note): Arrival
    {
        $arrival = $this->arrivals->save($this->get($id)->resolve($note, $this->clock->now()));
        $this->history->record(Action::ArrivalResolved, $arrival->number, ['note' => $arrival->resolution]);

        return $arrival;
    }

    private function get(int $id): Arrival
    {
        return $this->arrivals->find($id) ?? throw new ArrivalNotFound("Nu există sosirea {$id}.");
    }
}
