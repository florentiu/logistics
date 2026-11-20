<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Încărcăturile încărcate: din planul cărei zile, care (mașina „flota:<id>” sau
 * transportatorul), cât (comenzi, colete), când și cine. Una singură pe plan și cheie.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('loads', function (Blueprint $table) {
            $table->id();
            $table->string('plan_date', 10);
            $table->string('load_key', 40);
            $table->string('title', 120);
            $table->unsignedInteger('orders');
            $table->unsignedInteger('parcels');
            $table->dateTime('loaded_at');
            $table->string('user_name', 120);
            $table->unique(['plan_date', 'load_key']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('loads');
    }
};
