<?php

namespace App\Modules\Orders\Infrastructure;

use Illuminate\Database\ConnectionInterface;
use Illuminate\Database\Query\Builder;

/** Căutarea din pagina Comenzi și forma comenzilor în /api/comenzi. */
final class OrderSearch
{
    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    /**
     * @param string|null       $date    Y-m-d: comenzile primite în ziua respectivă
     * @param list<string>|null $numbers doar comenzile acestea (de ex. după transport)
     */
    public function query(?string $date, ?string $search, ?string $zone, ?array $numbers = null): Builder
    {
        $query = $this->db->table('orders');
        if ($date) {
            $query->where('received_at', '>=', "{$date} 00:00:00")->where('received_at', '<=', "{$date} 23:59:59");
        }
        if ($search) {
            // fără să conteze literele mari (ILIKE în PostgreSQL)
            $query->where(static fn (Builder $q) => $q->whereLike('number', "%{$search}%")
                ->orWhereLike('client', "%{$search}%")
                ->orWhereLike('city', "%{$search}%"));
        }
        if ($zone) {
            $query->where('zone', $zone);
        }
        if ($numbers !== null) {
            $query->whereIn('number', $numbers);
        }

        return $query;
    }

    /**
     * Pentru API: pachetele decodate și numerele ca numere.
     *
     * @param array<string, mixed> $row
     * @return array<string, mixed>
     */
    public static function present(array $row): array
    {
        return [
            'number'      => $row['number'],
            'received_at' => $row['received_at'],
            'client'      => $row['client'],
            'city'        => $row['city'],
            'county'      => $row['county'],
            'zone'        => $row['zone'],
            'lat'         => (float) $row['lat'],
            'lng'         => (float) $row['lng'],
            'parcels'     => (int) $row['parcels'],
            'weight_kg'   => (float) $row['weight_kg'],
            'volume_m3'   => (float) $row['volume_m3'],
            'packages'    => json_decode($row['packages'], true),
        ];
    }
}
