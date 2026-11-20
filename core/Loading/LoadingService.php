<?php

namespace Tms\Loading;

use DateTimeImmutable;
use Tms\Fleet\FleetRepository;
use Tms\History\Action;
use Tms\History\History;
use Tms\Orders\OrderRepository;
use Tms\Planning\PlanItem;
use Tms\Planning\PlanRepository;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;
use Tms\Shared\CurrentUser;
use Tms\Transport\Method;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;

/**
 * Încărcarea pe curse: legătura dintre planul confirmat (ce pleacă, cu ce mașină sau
 * prin ce transportator) și depozit (ce e cules). O încărcătură se încarcă doar când
 * toate comenzile ei sunt culese; atunci marfa lor iese din depozit (PickingService),
 * iar încărcarea rămâne scrisă, cu ora și omul, și în istoric.
 */
final readonly class LoadingService
{
    public function __construct(
        private PlanRepository $plans,
        private OrderRepository $orders,
        private PickRepository $picks,
        private PickingService $picking,
        private FleetRepository $fleet,
        private SettingsStore $settings,
        private LoadRepository $loads,
        private History $history,
        private Clock $clock,
        private CurrentUser $user,
    ) {
    }

    /** Planul care se încarcă acum: ultimul confirmat până azi (Y-m-d), sau null. */
    public function currentDay(): ?string
    {
        return $this->plans->lastConfirmedDay($this->clock->now()->format('Y-m-d'));
    }

    /**
     * Încărcăturile planului confirmat al zilei: mașinile (după număr), apoi
     * transportatorii (în ordinea din Setări). Gol dacă ziua nu e confirmată.
     *
     * @return list<Load>
     */
    public function loads(string $planDate): array
    {
        $items = array_values(array_filter($this->plans->confirmedItems($planDate), static fn (PlanItem $i) => $i->lane !== Method::Neplanificat->value));
        if ($items === []) {
            return [];
        }
        $numbers  = array_map(static fn (PlanItem $i) => $i->orderNumber, $items);
        $orders   = $this->orders->findMany($numbers);
        $picks    = $this->picks->forOrders($numbers);
        $loaded   = $this->loads->on($planDate);
        $carriers = $this->settings->load()->rules->carriers;
        $vehicles = [];
        foreach ($this->fleet->all() as $vehicle) {
            $vehicles[$vehicle->id] = $vehicle;
        }

        $carrierIds = array_map(static fn ($c) => $c->id, $carriers->list);
        $groups     = []; // cheia încărcăturii → mașina, numele, locul în listă, comenzile
        foreach ($items as $item) {
            $order = $orders[$item->orderNumber] ?? null;
            if ($order === null) {
                continue; // nu mai e în bază
            }
            if ($item->lane === Method::Flota->value) {
                $vehicle        = $vehicles[(string) $item->vehicleId] ?? null;
                $title          = $vehicle->plate ?? "Mașina {$item->vehicleId}";
                $key            = Load::vehicleKey((string) $item->vehicleId);
                $groups[$key] ??= ['vehicle' => $vehicle, 'title' => $title, 'sort' => "0|{$title}", 'byStop' => true, 'orders' => []];
            } else {
                $position       = array_search($item->lane, $carrierIds, true);
                $key            = $item->lane;
                $groups[$key] ??= ['vehicle' => null, 'title' => $carriers->find($item->lane)->name ?? $item->lane, 'sort' => sprintf('1|%03d', $position === false ? 999 : $position), 'byStop' => false, 'orders' => []];
            }
            $groups[$key]['orders'][] = new LoadOrder($order, $item->stop, $picks[$item->orderNumber] ?? null);
        }
        uasort($groups, static fn (array $a, array $b) => $a['sort'] <=> $b['sort']);

        $result = [];
        foreach ($groups as $key => $group) {
            $loadOrders = $group['orders'];
            // mașina: ultima oprire intră prima; transportatorul: după numărul comenzii
            usort($loadOrders, $group['byStop']
                ? static fn (LoadOrder $a, LoadOrder $b) => [$b->stop ?? 0, $a->order->number] <=> [$a->stop ?? 0, $b->order->number]
                : static fn (LoadOrder $a, LoadOrder $b) => $a->order->number <=> $b->order->number);
            $result[] = new Load($planDate, (string) $key, $group['title'], $group['vehicle'], $loadOrders, $loaded[$key] ?? null);
        }

        return $result;
    }

    /** S-a încărcat: marfa culeasă a comenzilor iese din depozit, iar încărcarea rămâne scrisă. */
    public function load(string $planDate, string $key): Load
    {
        $load = $this->find($planDate, $key);
        if ($load->loaded !== null) {
            throw new InvalidLoad("{$load->title} e încărcată deja (la {$load->loaded->at->format('H:i')}, de {$load->loaded->by}).");
        }
        $waiting = array_map(static fn (LoadOrder $o) => $o->order->number, $load->waiting());
        if ($waiting !== []) {
            throw new InvalidLoad($load->title . ': ' . (count($waiting) === 1
                ? "comanda {$waiting[0]} nu e culeasă. Culege-o întâi."
                : count($waiting) . ' comenzi nu sunt culese (' . implode(', ', array_slice($waiting, 0, 5)) . (count($waiting) > 5 ? ' …' : '') . '). Culege-le întâi.'));
        }

        foreach ($load->orders as $order) {
            if ($order->pick?->status === PickStatus::Picked && $order->pick->id !== null) {
                $this->picking->load($order->pick->id);
            }
        }
        $this->loads->save(new Loaded($planDate, $key, $load->title, count($load->orders), $load->parcels(), $this->clock->now(), $this->user->actor()->name));
        $this->history->record(Action::LoadDone, $load->title, ['plan' => $planDate, 'orders' => count($load->orders), 'parcels' => $load->parcels()]);

        return $this->find($planDate, $key);
    }

    private function find(string $planDate, string $key): Load
    {
        $day = DateTimeImmutable::createFromFormat('!Y-m-d', $planDate);

        return array_find($this->loads($planDate), static fn (Load $l) => $l->key === $key)
            ?? throw new InvalidLoad('Nu există încărcătura aceasta în planul confirmat din ' . ($day ? $day->format('d.m.Y') : $planDate) . '.');
    }
}
