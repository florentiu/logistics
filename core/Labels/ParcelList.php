<?php

namespace Tms\Labels;

use Tms\Planning\MoveTarget;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanService;
use Tms\Transport\Method;

/**
 * Coletele din planul de azi, grupate pe transport (pagina Foi colete): întâi
 * cursele dubelor, apoi fiecare transportator și ce e neplanificat.
 */
final readonly class ParcelList
{
    public function __construct(private PlanService $planning, private LabelCorrections $corrections)
    {
    }

    /** @return list<array{id: string, method: string, title: string, orders: list<array<string, mixed>>}> */
    public function groups(): array
    {
        $day    = $this->planning->plan();
        $plan   = $day->plan;
        $edited = array_flip($this->corrections->editedKeys());
        $list   = static fn (array $orders): array => array_map(static fn (PlannedOrder $o) => self::parcelsOf($o, $edited), $orders);
        $groups = [];

        foreach ($plan->trips as $trip) {
            if (! $trip->isEmpty()) {
                $groups[] = [
                    'id'     => (string) MoveTarget::vehicle($trip->vehicle->id),
                    'method' => Method::Flota->value,
                    'title'  => "{$trip->vehicle->plate} → {$trip->destination}",
                    'orders' => $list($trip->stops),
                ];
            }
        }

        $carriers = $day->settings->rules->carriers;
        foreach ([...$carriers->ids(), Method::Neplanificat->value] as $lane) {
            $orders = $plan->ordersIn($lane);
            if ($orders) {
                $groups[] = [
                    'id'     => $lane,
                    'method' => $lane,
                    'title'  => $carriers->find($lane)->name ?? Method::Neplanificat->title(),
                    'orders' => $list($orders),
                ];
            }
        }

        return $groups;
    }

    /**
     * O comandă din listă: coletele ei și dacă au corecturi.
     *
     * @param array<string, int> $edited cheile cu corecturi (comenzi și colete)
     * @return array<string, mixed>
     */
    private static function parcelsOf(PlannedOrder $planned, array $edited): array
    {
        $order   = $planned->order;
        $parcels = [];
        foreach ($order->packages as $i => $package) {
            $code      = (string) new ParcelCode($order->number, $i + 1);
            $parcels[] = [
                'n'      => $i + 1,
                'code'   => $code,
                'dims'   => "{$package->l}×{$package->w}×{$package->h} cm",
                'kg'     => $package->kg,
                'edited' => isset($edited[$order->number]) || isset($edited[$code]),
            ];
        }

        return [
            'id'      => $order->number,
            'client'  => $order->client,
            'city'    => $order->city,
            'county'  => $order->county,
            'stop'    => $planned->stop,
            'parcels' => $parcels,
        ];
    }
}
