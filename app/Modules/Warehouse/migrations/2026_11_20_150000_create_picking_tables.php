<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Schema;

/**
 * Culegerea: lista fiecărei comenzi (de pe ce rafturi se ia fiecare produs, cât s-a
 * cules) și ieșirea din depozit la încărcare (mișcarea fără locație de destinație).
 * Zonele de recepție și de expediere sunt ale oricărui depozit: se pun aici.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('picks', function (Blueprint $table) {
            $table->id();
            $table->string('order_number', 20)->unique();
            $table->string('client', 120);
            $table->string('status', 20)->index(); // Tms\Warehouse\PickStatus
            $table->dateTime('created_at');
            $table->dateTime('picked_at')->nullable();
            $table->dateTime('loaded_at')->nullable();
            $table->string('picker', 120)->default('');
        });

        Schema::create('pick_lines', function (Blueprint $table) {
            $table->id();
            $table->foreignId('pick_id')->constrained('picks')->cascadeOnDelete();
            $table->unsignedSmallInteger('position');
            $table->string('sku', 40);
            $table->string('name', 120);
            $table->string('unit', 10);
            $table->decimal('quantity', 14, 3);
            $table->string('location', 20)->nullable(); // null = lipsă stoc
            $table->decimal('picked', 14, 3)->nullable();
        });

        // încărcarea scoate marfa din depozit: mișcarea nu mai are locație de destinație
        Schema::table('stock_moves', function (Blueprint $table) {
            $table->string('to_location', 20)->nullable()->change();
        });

        DB::table('locations')->insertOrIgnore([
            ['code' => 'RECEPTIE', 'rack_row' => '', 'rack_column' => 0, 'rack_level' => 0, 'blocked_reason' => null],
            ['code' => 'EXPEDIERE', 'rack_row' => '', 'rack_column' => 0, 'rack_level' => 0, 'blocked_reason' => null],
        ]);
    }

    public function down(): void
    {
        Schema::table('stock_moves', function (Blueprint $table) {
            $table->string('to_location', 20)->nullable(false)->change();
        });
        Schema::dropIfExists('pick_lines');
        Schema::dropIfExists('picks');
    }
};
