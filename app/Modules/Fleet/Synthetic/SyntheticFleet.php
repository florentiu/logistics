<?php

namespace App\Modules\Fleet\Synthetic;

use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use Illuminate\Database\ConnectionInterface;

/**
 * Flota sintetică: trei dube și un camion de 7,5 t, doar dacă firma nu are încă nicio
 * mașină. O flotă existentă (pusă de mână) rămâne cum e.
 */
final class SyntheticFleet implements SyntheticSource
{
    /** [id, număr, tip, lungime, lățime, înălțime (cm), sarcină utilă (kg), șofer] */
    private const VEHICLES = [
        ['v1', 'B 01 TMS', 'Dubă', 430, 175, 190, 1200, 'Andrei Popa'],
        ['v2', 'B 02 TMS', 'Dubă', 430, 175, 190, 1200, 'Mihai Ionescu'],
        ['v3', 'B 03 TMS', 'Dubă', 430, 175, 190, 1200, 'Vasile Stan'],
        ['v4', 'B 04 TMS', 'Camion 7,5 t', 620, 245, 240, 3500, 'Ion Dobre'],
    ];

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function receive(Timeline $timeline): ?string
    {
        if ($this->db->table('vehicles')->exists()) {
            return null;
        }
        foreach (self::VEHICLES as $sort => [$id, $plate, $type, $l, $w, $h, $payload, $driver]) {
            $this->db->table('vehicles')->insert([
                'id' => $id, 'plate' => $plate, 'type' => $type, 'cargo_l' => $l, 'cargo_w' => $w, 'cargo_h' => $h,
                'payload' => $payload, 'driver' => $driver, 'sort' => $sort + 1,
            ]);
        }

        return 'Flotă: ' . count(self::VEHICLES) . ' mașini';
    }

    public function operate(Timeline $timeline): ?string
    {
        return null;
    }
}
