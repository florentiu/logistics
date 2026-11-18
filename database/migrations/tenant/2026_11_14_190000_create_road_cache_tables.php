<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/** Distanțele și drumurile aflate de la serverul de rutare (baza firmei: conțin adresele clienților). */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('road_distances', function (Blueprint $table) {
            $table->string('from_key', 24); // "lat,lng" cu 5 zecimale
            $table->string('to_key', 24);
            $table->double('km');
            $table->double('minutes');
            $table->primary(['from_key', 'to_key']);
        });

        Schema::create('road_routes', function (Blueprint $table) {
            $table->string('route_key', 40)->primary(); // sha1 din punctele traseului
            $table->double('km');
            $table->double('minutes');
            $table->text('geometry'); // JSON: [[lat, lng], ...]
            $table->dateTime('created_at');
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('road_routes');
        Schema::dropIfExists('road_distances');
    }
};
