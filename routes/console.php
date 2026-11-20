<?php

use Illuminate\Foundation\Inspiring;
use Illuminate\Support\Facades\Artisan;

Artisan::command('inspire', function () {
    $this->comment(Inspiring::quote());
})->purpose('Display an inspiring quote');

// Stările expedierilor de la transportatori (pe lângă webhook-uri): la 15 minute
Illuminate\Support\Facades\Schedule::command('tms:urmarire')->everyFifteenMinutes()->withoutOverlapping();
