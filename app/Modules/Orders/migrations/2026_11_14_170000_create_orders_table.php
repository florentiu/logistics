<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/** Comenzile primite (baza firmei). */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('orders', function (Blueprint $table) {
            $table->id();
            $table->string('number', 20)->unique();
            $table->dateTime('received_at')->index();
            $table->string('client', 120);
            $table->string('client_cui', 20)->nullable();
            $table->string('street', 100)->nullable();
            $table->string('street_no', 20)->nullable();
            $table->string('postal_code', 10)->nullable();
            $table->string('city', 60);
            $table->string('county', 4);
            $table->string('zone', 40)->index();
            $table->double('lat');
            $table->double('lng');
            $table->integer('parcels');
            $table->double('weight_kg');
            $table->double('volume_m3');
            $table->text('packages');          // JSON: [{l, w, h, kg}] în cm / kg
            $table->text('lines')->nullable(); // JSON: [{sku?, cn, name, qty, unit, netKg, grossKg, valueLei}] (culegere, e-Transport)
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('orders');
    }
};
