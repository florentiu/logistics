<?php

namespace App\Database\Seeds;

use App\Libraries\DemoData;
use CodeIgniter\Database\Seeder;

/**
 * Comenzi demo pentru ultimele 7 zile, până acum.
 * php spark db:seed DemoOrdersSeeder
 */
class DemoOrdersSeeder extends Seeder
{
    public function run(): void
    {
        $table = $this->db->table('orders');
        $table->truncate();

        foreach (array_chunk(DemoData::orders(), 100) as $chunk) {
            $table->insertBatch($chunk);
        }
    }
}
