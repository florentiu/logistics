<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use Database\Seeders\TenantDatabaseSeeder;
use Illuminate\Http\JsonResponse;
use Illuminate\Support\Facades\Artisan;

/** POST /api/demo/reset: regenerează datele demo ale firmei (flota, comenzile, planurile; nu utilizatorii). */
class DemoController extends Controller
{
    public function reset(): JsonResponse
    {
        Artisan::call('db:seed', ['--class' => TenantDatabaseSeeder::class, '--force' => true]);

        return $this->json(['ok' => true]);
    }
}
