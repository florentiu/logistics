<?php

namespace App\Database\Migrations;

use CodeIgniter\Database\Migration;

/**
 * Planificarea pe server: flota, setările, mutările manuale și planurile confirmate.
 */
class CreatePlanning extends Migration
{
    public function up(): void
    {
        // Mașinile flotei proprii
        $this->forge->addField([
            'id'      => ['type' => 'VARCHAR', 'constraint' => 10],
            'plate'   => ['type' => 'VARCHAR', 'constraint' => 20],
            'type'    => ['type' => 'VARCHAR', 'constraint' => 40],
            'cargo_l' => ['type' => 'INTEGER'], // spațiul de încărcare, cm
            'cargo_w' => ['type' => 'INTEGER'],
            'cargo_h' => ['type' => 'INTEGER'],
            'payload' => ['type' => 'INTEGER'], // sarcina utilă, kg
            'driver'  => ['type' => 'VARCHAR', 'constraint' => 80],
            'sort'    => ['type' => 'INTEGER', 'default' => 0],
        ]);
        $this->forge->addPrimaryKey('id');
        $this->forge->createTable('vehicles');

        // Setările planificării (JSON)
        $this->forge->addField([
            'name'  => ['type' => 'VARCHAR', 'constraint' => 40],
            'value' => ['type' => 'TEXT'],
        ]);
        $this->forge->addPrimaryKey('name');
        $this->forge->createTable('settings');

        // Mutările făcute de dispecer (peste propunerea automată)
        $this->forge->addField([
            'order_number' => ['type' => 'VARCHAR', 'constraint' => 20],
            'target'       => ['type' => 'VARCHAR', 'constraint' => 20], // flota | vehicle:v1 | platforma | curier | neplanificat
            'moved_at'     => ['type' => 'DATETIME'],
        ]);
        $this->forge->addPrimaryKey('order_number');
        $this->forge->createTable('order_moves');

        // Planurile confirmate, pe zile
        $this->forge->addField([
            'plan_date'    => ['type' => 'VARCHAR', 'constraint' => 10], // Y-m-d
            'confirmed_at' => ['type' => 'DATETIME'],
        ]);
        $this->forge->addPrimaryKey('plan_date');
        $this->forge->createTable('plans');

        // Ce s-a confirmat pentru fiecare comandă
        $this->forge->addField([
            'id'           => ['type' => 'INTEGER', 'auto_increment' => true],
            'plan_date'    => ['type' => 'VARCHAR', 'constraint' => 10],
            'order_number' => ['type' => 'VARCHAR', 'constraint' => 20],
            'method'       => ['type' => 'VARCHAR', 'constraint' => 20],
            'vehicle_id'   => ['type' => 'VARCHAR', 'constraint' => 10, 'null' => true],
            'stop'         => ['type' => 'INTEGER', 'null' => true],
            'reason'       => ['type' => 'VARCHAR', 'constraint' => 200],
        ]);
        $this->forge->addPrimaryKey('id');
        $this->forge->addKey('plan_date');
        $this->forge->addKey('order_number');
        $this->forge->addKey('method');
        $this->forge->createTable('plan_items');
    }

    public function down(): void
    {
        foreach (['plan_items', 'plans', 'order_moves', 'settings', 'vehicles'] as $table) {
            $this->forge->dropTable($table, true);
        }
    }
}
