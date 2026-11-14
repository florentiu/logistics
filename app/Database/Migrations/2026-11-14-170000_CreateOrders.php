<?php

namespace App\Database\Migrations;

use CodeIgniter\Database\Migration;

class CreateOrders extends Migration
{
    public function up(): void
    {
        $this->forge->addField([
            'id'          => ['type' => 'INTEGER', 'auto_increment' => true],
            'number'      => ['type' => 'VARCHAR', 'constraint' => 20],
            'received_at' => ['type' => 'DATETIME'],
            'client'      => ['type' => 'VARCHAR', 'constraint' => 120],
            'city'        => ['type' => 'VARCHAR', 'constraint' => 60],
            'county'      => ['type' => 'VARCHAR', 'constraint' => 4],
            'zone'        => ['type' => 'VARCHAR', 'constraint' => 40],
            'lat'         => ['type' => 'DOUBLE'],
            'lng'         => ['type' => 'DOUBLE'],
            'parcels'     => ['type' => 'INTEGER'],
            'weight_kg'   => ['type' => 'DOUBLE'],
            'volume_m3'   => ['type' => 'DOUBLE'],
            'packages'    => ['type' => 'TEXT'], // JSON: [{l, w, h, kg}] în cm / kg
        ]);
        $this->forge->addPrimaryKey('id');
        $this->forge->addUniqueKey('number');
        $this->forge->addKey('received_at');
        $this->forge->addKey('zone');
        $this->forge->createTable('orders');
    }

    public function down(): void
    {
        $this->forge->dropTable('orders');
    }
}
