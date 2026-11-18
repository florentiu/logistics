<?php

namespace Tms\Demo;

use Tms\Orders\OrderRepository;
use Tms\Planning\PlanService;
use Tms\Shared\Clock;

/** O comandă nouă, primită „acum” (doar pentru demo). */
final class OrderSimulator
{
    public function __construct(
        private readonly OrderRepository $orders,
        private readonly PlanService $planning,
        private readonly Clock $clock,
    ) {
    }

    /** @return array{order: array, transport: array{method: ?string, reason: string}} comanda și unde merge */
    public function simulate(): array
    {
        mt_srand(); // datele demo pun o sămânță fixă pe zi; aici vrem o comandă la întâmplare
        $order           = DemoData::order($this->clock->now());
        $order['number'] = $this->orders->nextNumber();
        $this->orders->add($order);

        return ['order' => $order, 'transport' => $this->planning->transportFor([$order['number']])[$order['number']]];
    }
}
