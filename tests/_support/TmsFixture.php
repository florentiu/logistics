<?php

namespace Tests\Support;

use App\Libraries\DemoData;
use DateTimeImmutable;

/**
 * Date fixe pentru teste: flota demo și comenzile demo din 7 zile până la
 * 18.11.2026, 17:00 (generatorul dă mereu aceleași comenzi pentru aceeași zi).
 * Planul acelei zile = comenzile de la 17.11, 16:00 până la 18.11, 16:00.
 *
 * Folosește DatabaseTestTrait (baza SQLite în memorie, migrările App).
 */
trait TmsFixture
{
    protected $namespace = 'App';

    protected static function now(): DateTimeImmutable
    {
        return new DateTimeImmutable('2026-11-18 17:00:00');
    }

    protected function loadFixture(): void
    {
        $this->db->table('vehicles')->insertBatch(DemoData::FLEET);
        foreach (array_chunk(DemoData::orders(7, self::now()), 100) as $chunk) {
            $this->db->table('orders')->insertBatch($chunk);
        }
    }

    /** Numerele comenzilor din planul zilei fixe, în ordinea primirii. */
    protected function windowNumbers(): array
    {
        return array_column($this->db->table('orders')
            ->where('received_at >=', '2026-11-17 16:00:00')
            ->where('received_at <', '2026-11-18 16:00:00')
            ->orderBy('received_at')->get()->getResultArray(), 'number');
    }

    /** Câteva mutări ale dispecerului, ca să trecem și prin drumul „manual”. */
    protected function loadMoves(): array
    {
        $numbers = $this->windowNumbers();
        $moves   = [
            $numbers[0]  => 'platforma',
            $numbers[5]  => 'vehicle:v2',
            $numbers[10] => 'neplanificat',
            $numbers[15] => 'flota',
        ];
        foreach ($moves as $number => $target) {
            $this->db->table('order_moves')->insert(['order_number' => $number, 'target' => $target, 'moved_at' => '2026-11-18 16:30:00']);
        }

        return $moves;
    }
}
