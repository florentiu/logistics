<?php

namespace App\Database\Migrations;

use CodeIgniter\Database\Migration;

/**
 * Corecturile făcute de mână pe foile din tiplă.
 * Cheia e comanda ("CMD-30337": se aplică tuturor coletelor) sau coletul ("CMD-30337-03").
 */
class CreateLabelOverrides extends Migration
{
    public function up(): void
    {
        $this->forge->addField([
            'key'        => ['type' => 'VARCHAR', 'constraint' => 30],
            'fields'     => ['type' => 'TEXT'], // JSON: {"recipient.street": "...", ...}
            'updated_at' => ['type' => 'DATETIME'],
        ]);
        $this->forge->addPrimaryKey('key');
        $this->forge->createTable('label_overrides');
    }

    public function down(): void
    {
        $this->forge->dropTable('label_overrides', true);
    }
}
