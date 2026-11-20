<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Corecturile de mână ale foilor din tiplă. Cheia e comanda ("CMD-30337": se aplică
 * tuturor coletelor) sau coletul ("CMD-30337-03").
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('label_overrides', function (Blueprint $table) {
            $table->string('key', 30)->primary();
            $table->text('fields'); // JSON: {"recipient.street": "...", ...}
            $table->dateTime('updated_at');
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('label_overrides');
    }
};
