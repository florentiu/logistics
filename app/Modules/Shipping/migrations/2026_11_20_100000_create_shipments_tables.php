<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Expedierile (câte una pe comandă trimisă printr-un transportator) și pașii lor:
 * fiecare schimbare de stare, de mână, din plan sau de la transportator.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('shipments', function (Blueprint $table) {
            $table->id();
            $table->string('order_number', 30)->index();
            $table->date('plan_date');
            $table->string('carrier_id', 30);      // cheia transportatorului din Setări
            $table->string('status', 20)->index(); // Tms\Shipping\ShipmentStatus
            $table->string('awb', 40)->nullable()->index();
            $table->unsignedInteger('parcels');
            $table->dateTime('created_at');
            $table->dateTime('updated_at')->index();
        });

        Schema::create('shipment_events', function (Blueprint $table) {
            $table->id();
            $table->foreignId('shipment_id')->constrained('shipments')->cascadeOnDelete();
            $table->dateTime('at');
            $table->string('status', 20);
            $table->string('note', 255)->default('');
            $table->string('source', 20); // manual, plan, carrier
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('shipment_events');
        Schema::dropIfExists('shipments');
    }
};
