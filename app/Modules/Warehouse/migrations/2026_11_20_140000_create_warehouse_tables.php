<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Depozitul: locațiile (rafturile și zona de recepție), stocul pe locații (cât e din
 * fiecare produs) și registrul mișcărilor de stoc (fiecare intrare și mutare).
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('locations', function (Blueprint $table) {
            $table->string('code', 20)->primary();      // „B-04-2” sau RECEPTIE
            $table->string('rack_row', 4)->default('');
            $table->unsignedSmallInteger('rack_column')->default(0);
            $table->unsignedSmallInteger('rack_level')->default(0);
            $table->string('blocked_reason', 120)->nullable(); // null = se poate folosi
        });

        Schema::create('stock', function (Blueprint $table) {
            $table->id();
            $table->string('location', 20)->index();
            $table->string('product_code', 40)->index();
            $table->string('product_name', 120);
            $table->string('unit', 10);
            $table->decimal('quantity', 14, 3);
            $table->dateTime('since');                  // ultima intrare sau ieșire
            $table->unique(['location', 'product_code']);
        });

        Schema::create('stock_moves', function (Blueprint $table) {
            $table->id();
            $table->dateTime('at')->index();
            $table->string('kind', 20);                 // Tms\Warehouse\MoveKind
            $table->string('product_code', 40)->index();
            $table->string('product_name', 120);
            $table->string('unit', 10);
            $table->decimal('quantity', 14, 3);
            $table->string('from_location', 20)->nullable();
            $table->string('to_location', 20);
            $table->string('reference', 40)->default(''); // avizul, la intrări
            $table->string('user_name', 120);
            $table->index(['reference', 'product_code']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('stock_moves');
        Schema::dropIfExists('stock');
        Schema::dropIfExists('locations');
    }
};
