<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Sosirile de marfă (un aviz al furnizorului = o sosire) și produsele lor: cât a
 * anunțat furnizorul și, după recepție, cât a venit și cât e deteriorat.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('arrivals', function (Blueprint $table) {
            $table->id();
            $table->string('number', 40)->unique();   // numărul avizului (din ERP)
            $table->string('supplier', 120);
            $table->string('supplier_cui', 20)->nullable();
            $table->dateTime('expected_at')->index();
            $table->unsignedSmallInteger('slot_minutes');
            $table->unsignedSmallInteger('dock')->nullable();
            $table->string('plate', 20)->nullable();
            $table->string('status', 20)->index(); // Tms\Inbound\ArrivalStatus
            $table->dateTime('announced_at');
            $table->dateTime('arrived_at')->nullable();
            $table->dateTime('docked_at')->nullable();
            $table->dateTime('received_at')->nullable();
            $table->dateTime('departed_at')->nullable();
            $table->dateTime('resolved_at')->nullable();
            $table->string('resolution', 200)->default('');
        });

        Schema::create('arrival_lines', function (Blueprint $table) {
            $table->id();
            $table->foreignId('arrival_id')->constrained('arrivals')->cascadeOnDelete();
            $table->unsignedSmallInteger('position');
            $table->string('code', 40);
            $table->string('name', 120);
            $table->string('unit', 10);
            $table->decimal('expected', 12, 3);
            $table->decimal('received', 12, 3)->nullable();
            $table->decimal('damaged', 12, 3)->default(0);
            $table->unique(['arrival_id', 'code']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('arrival_lines');
        Schema::dropIfExists('arrivals');
    }
};
