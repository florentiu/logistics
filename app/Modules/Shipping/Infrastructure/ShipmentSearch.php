<?php

namespace App\Modules\Shipping\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Illuminate\Database\Query\Builder;

/** Lista din pagina Expedieri: expedierile cu clientul și localitatea comenzii, după filtre. */
final class ShipmentSearch
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    /**
     * @param ?string $status  o stare (Tms\Shipping\ShipmentStatus) sau null = toate
     * @param ?string $search  o parte din comandă, client sau AWB (fără să conteze literele mari)
     * @param ?string $carrier cheia transportatorului
     */
    public function query(?string $status, ?string $search, ?string $carrier): Builder
    {
        $query = $this->db->table('shipments')
            ->leftJoin('orders', 'orders.number', '=', 'shipments.order_number')
            ->select('shipments.*', 'orders.client', 'orders.city', 'orders.county');
        if ($status) {
            $query->where('shipments.status', $status);
        }
        if ($carrier) {
            $query->where('shipments.carrier_id', $carrier);
        }
        if ($search) {
            $query->where(static fn (Builder $q) => $q->whereLike('shipments.order_number', "%{$search}%")
                ->orWhereLike('shipments.awb', "%{$search}%")
                ->orWhereLike('orders.client', "%{$search}%"));
        }

        return $query->orderByDesc('shipments.updated_at')->orderByDesc('shipments.id');
    }
}
