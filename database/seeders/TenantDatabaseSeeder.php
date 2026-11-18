<?php

namespace Database\Seeders;

use DateTimeImmutable;
use Illuminate\Database\Seeder;
use Illuminate\Support\Facades\DB;
use Tms\Demo\DemoData;
use Tms\Planning\PlanService;

/**
 * Datele demo ale unei firme: flota, comenzile din ultimele 7 zile și planurile
 * confirmate ale zilelor trecute. Șterge mutările și setările (nu și utilizatorii).
 * Rulează în baza firmei: php artisan tenants:seed --tenants=<firma>
 */
class TenantDatabaseSeeder extends Seeder
{
    public function run(): void
    {
        foreach (['plan_items', 'plans', 'order_moves', 'settings', 'orders', 'vehicles', 'label_overrides'] as $table) {
            DB::table($table)->delete();
        }

        DB::table('vehicles')->insert(DemoData::FLEET);
        foreach (array_chunk(DemoData::orders(), 100) as $chunk) {
            DB::table('orders')->insert($chunk);
        }

        $planning = app(PlanService::class);
        $today    = new DateTimeImmutable('today');
        for ($d = 6; $d >= 1; $d--) {
            $planning->confirmPastDay($today->modify("-{$d} days"));
        }
    }
}
