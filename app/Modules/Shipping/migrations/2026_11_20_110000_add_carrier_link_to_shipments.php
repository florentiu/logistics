<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Legătura cu integrarea transportatorului: pagina de urmărire și referința lui
 * (la Innoship, curierul ales), cerută la etichetă, anulare și urmărire.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::table('shipments', function (Blueprint $table) {
            $table->string('tracking_url', 255)->nullable();
            $table->string('external_ref', 60)->nullable();
        });
    }

    public function down(): void
    {
        Schema::table('shipments', function (Blueprint $table) {
            $table->dropColumn(['tracking_url', 'external_ref']);
        });
    }
};
