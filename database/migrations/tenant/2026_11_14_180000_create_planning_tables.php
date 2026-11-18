<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/** Flota, setările, mutările dispecerului și planurile confirmate (baza firmei). */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('vehicles', function (Blueprint $table) {
            $table->string('id', 10)->primary();
            $table->string('plate', 20);
            $table->string('type', 40);
            $table->integer('cargo_l'); // spațiul de încărcare, cm
            $table->integer('cargo_w');
            $table->integer('cargo_h');
            $table->integer('payload'); // sarcina utilă, kg
            $table->string('driver', 80)->nullable();
            $table->integer('sort')->default(0);
        });

        // Setări ca JSON, pe nume: „planning”, „appearance”
        Schema::create('settings', function (Blueprint $table) {
            $table->string('name', 40)->primary();
            $table->text('value');
        });

        // Mutările făcute de dispecer (peste propunerea automată)
        Schema::create('order_moves', function (Blueprint $table) {
            $table->string('order_number', 20)->primary();
            $table->string('target', 20); // flota | vehicle:v1 | platforma | curier | neplanificat
            $table->dateTime('moved_at');
        });

        // Planurile confirmate, pe zile
        Schema::create('plans', function (Blueprint $table) {
            $table->string('plan_date', 10)->primary(); // Y-m-d
            $table->dateTime('confirmed_at');
        });

        // Ce s-a confirmat pentru fiecare comandă
        Schema::create('plan_items', function (Blueprint $table) {
            $table->id();
            $table->string('plan_date', 10)->index();
            $table->string('order_number', 20)->index();
            $table->string('method', 20)->index();
            $table->string('vehicle_id', 10)->nullable();
            $table->integer('stop')->nullable();
            $table->string('reason', 200);
        });
    }

    public function down(): void
    {
        foreach (['plan_items', 'plans', 'order_moves', 'settings', 'vehicles'] as $table) {
            Schema::dropIfExists($table);
        }
    }
};
