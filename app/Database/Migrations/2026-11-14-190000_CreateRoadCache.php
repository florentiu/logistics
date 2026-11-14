<?php

namespace App\Database\Migrations;

use CodeIgniter\Database\Migration;

/**
 * Cache pentru serverul de rutare: distanțe/durate între puncte și drumuri desenate.
 */
class CreateRoadCache extends Migration
{
    public function up(): void
    {
        $this->forge->addField([
            'from_key' => ['type' => 'VARCHAR', 'constraint' => 24], // "lat,lng" cu 5 zecimale
            'to_key'   => ['type' => 'VARCHAR', 'constraint' => 24],
            'km'       => ['type' => 'DOUBLE'],
            'minutes'  => ['type' => 'DOUBLE'],
        ]);
        $this->forge->addPrimaryKey(['from_key', 'to_key']);
        $this->forge->createTable('road_distances');

        $this->forge->addField([
            'route_key'  => ['type' => 'VARCHAR', 'constraint' => 40], // sha1 din punctele traseului
            'km'         => ['type' => 'DOUBLE'],
            'minutes'    => ['type' => 'DOUBLE'],
            'geometry'   => ['type' => 'TEXT'], // JSON: [[lat, lng], ...]
            'created_at' => ['type' => 'DATETIME'],
        ]);
        $this->forge->addPrimaryKey('route_key');
        $this->forge->createTable('road_routes');
    }

    public function down(): void
    {
        $this->forge->dropTable('road_routes', true);
        $this->forge->dropTable('road_distances', true);
    }
}
