<?php

namespace App\Models;

use CodeIgniter\Model;
use Config\Database;

class OrderModel extends Model
{
    /** Prefixul numerelor de comandă (CMD-30001). */
    public const NUMBER_PREFIX = 'CMD-';

    protected $table         = 'orders';
    protected $returnType    = 'array';
    protected $allowedFields = [
        'number', 'received_at', 'client', 'city', 'county', 'zone',
        'lat', 'lng', 'parcels', 'weight_kg', 'volume_m3', 'packages',
        'client_cui', 'street', 'street_no', 'postal_code', 'lines',
    ];

    /**
     * Filtrele din pagina Comenzi.
     *
     * @param string|null $date Y-m-d: comenzile primite în ziua respectivă
     */
    public function filter(?string $date, ?string $search, ?string $zone): static
    {
        if ($date) {
            $this->where('received_at >=', "{$date} 00:00:00")
                ->where('received_at <=', "{$date} 23:59:59");
        }
        if ($search) {
            $this->groupStart()
                ->like('number', $search)
                ->orLike('client', $search)
                ->orLike('city', $search)
                ->groupEnd();
        }
        if ($zone) {
            $this->where('zone', $zone);
        }

        return $this;
    }

    /** Pentru API: pachetele decodate și numerele ca numere. */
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

    /** La prima pornire (tabela goală) punem datele demo. */
    public function ensureDemoData(): void
    {
        if ($this->countAllResults() === 0) {
            Database::seeder()->call('DemoOrdersSeeder');
        }
    }

    public function nextNumber(): string
    {
        $last = $this->selectMax('id')->first()['id'] ?? 0;

        return self::NUMBER_PREFIX . (30001 + (int) $last);
    }
}
