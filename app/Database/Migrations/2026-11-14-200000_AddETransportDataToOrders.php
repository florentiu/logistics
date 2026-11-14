<?php

namespace App\Database\Migrations;

use CodeIgniter\Database\Migration;

/**
 * Datele cerute de declarația RO e-Transport: clientul (CUI), adresa de livrare
 * și liniile de marfă (cod NC, cantitate, greutăți, valoare).
 */
class AddETransportDataToOrders extends Migration
{
    public function up(): void
    {
        $this->forge->addColumn('orders', [
            'client_cui'  => ['type' => 'VARCHAR', 'constraint' => 20, 'null' => true],
            'street'      => ['type' => 'VARCHAR', 'constraint' => 100, 'null' => true],
            'street_no'   => ['type' => 'VARCHAR', 'constraint' => 20, 'null' => true],
            'postal_code' => ['type' => 'VARCHAR', 'constraint' => 10, 'null' => true],
            // JSON: [{cn, name, qty, unit, netKg, grossKg, valueLei}]
            'lines' => ['type' => 'TEXT', 'null' => true],
        ]);
    }

    public function down(): void
    {
        $this->forge->dropColumn('orders', ['client_cui', 'street', 'street_no', 'postal_code', 'lines']);
    }
}
