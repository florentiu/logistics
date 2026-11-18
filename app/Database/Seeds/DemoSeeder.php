<?php

namespace App\Database\Seeds;

use CodeIgniter\Database\Seeder;
use Config\Services;
use DateTimeImmutable;
use Tms\Demo\DemoData;

/**
 * Toate datele demo: flota, comenzile din ultimele 7 zile și planurile
 * confirmate ale zilelor trecute. Șterge mutările și setările.
 *
 * php spark db:seed DemoSeeder
 */
class DemoSeeder extends Seeder
{
    public function run(): void
    {
        $vehicles = $this->db->table('vehicles');
        $vehicles->truncate();
        $vehicles->insertBatch(DemoData::FLEET);

        $this->call('DemoOrdersSeeder');

        foreach (['order_moves', 'plans', 'plan_items', 'settings'] as $table) {
            $this->db->table($table)->truncate();
        }

        $planning = Services::planService($this->db);
        $today    = new DateTimeImmutable('today');
        for ($d = 6; $d >= 1; $d--) {
            $planning->confirmPastDay($today->modify("-{$d} days"));
        }
    }
}
