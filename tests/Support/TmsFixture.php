<?php

namespace Tests\Support;

use DateTimeImmutable;
use Illuminate\Support\Facades\DB;
use Tms\Demo\DemoData;

/**
 * Date fixe pentru teste: flota demo și comenzile demo din 7 zile până la
 * 18.11.2026, 17:00 (generatorul dă mereu aceleași comenzi pentru aceeași zi).
 * Planul acelei zile = comenzile de la 17.11, 16:00 până la 18.11, 16:00.
 */
trait TmsFixture
{
    protected static function now(): DateTimeImmutable
    {
        return new DateTimeImmutable('2026-11-18 17:00:00');
    }

    protected function loadFixture(): void
    {
        DB::table('vehicles')->insert(DemoData::FLEET);
        foreach (array_chunk(DemoData::orders(7, self::now()), 100) as $chunk) {
            DB::table('orders')->insert($chunk);
        }
    }

    /** Numerele comenzilor din planul zilei fixe, în ordinea primirii. */
    protected function windowNumbers(): array
    {
        return DB::table('orders')
            ->where('received_at', '>=', '2026-11-17 16:00:00')
            ->where('received_at', '<', '2026-11-18 16:00:00')
            ->orderBy('received_at')->orderBy('id')->pluck('number')->all();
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
            DB::table('order_moves')->insert(['order_number' => $number, 'target' => $target, 'moved_at' => '2026-11-18 16:30:00']);
        }

        return $moves;
    }
}
