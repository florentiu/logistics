<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Istoricul acțiunilor: cine a mutat, cine a confirmat, cine a corectat și când.
 * Numele utilizatorului se scrie în rând (nu doar id-ul), ca istoricul să rămână
 * corect și după ce un cont e redenumit sau șters; de aceea user_id nu are cheie străină.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::create('history', function (Blueprint $table) {
            $table->id();
            $table->dateTime('at')->index();
            $table->unsignedBigInteger('user_id')->nullable(); // null = sistemul
            $table->string('user_name');
            $table->string('action', 40);  // Tms\History\Action
            $table->string('subject', 40)->index(); // comanda, coletul sau ziua
            $table->text('details');       // JSON: valorile de atunci
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('history');
    }
};
