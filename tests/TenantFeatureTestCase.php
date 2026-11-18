<?php

namespace Tests;

use App\Models\Tenant;
use App\Models\User;
use Illuminate\Support\Facades\Artisan;
use Illuminate\Support\Facades\DB;
use Illuminate\Testing\TestResponse;
use Tms\Demo\DemoData;

/**
 * Teste HTTP pe o firmă reală: baza centrală de test (tms_testing) + firma „test”
 * (test.localhost, baza tms_firma_test). Firma se creează o dată; la fiecare test
 * datele ei se pun din nou: flota și comenzile demo până acum, plus un administrator
 * și un dispecer.
 */
abstract class TenantFeatureTestCase extends TestCase
{
    protected const PASSWORD = 'o-parola-de-test-lunga';

    private static bool $centralMigrated = false;

    protected Tenant $tenant;

    protected function setUp(): void
    {
        parent::setUp();

        if (! self::$centralMigrated) {
            Artisan::call('migrate', ['--force' => true]);
            self::$centralMigrated = true;
        }
        $this->tenant = $this->company('test', 'Firma Test SRL');

        $this->tenant->run(function () {
            Artisan::call('migrate', ['--path' => 'database/migrations/tenant', '--force' => true]);
            foreach (['plan_items', 'plans', 'order_moves', 'settings', 'label_overrides', 'orders', 'vehicles', 'users'] as $table) {
                DB::table($table)->delete();
            }
            DB::table('vehicles')->insert(DemoData::FLEET);
            foreach (array_chunk(DemoData::orders(7), 100) as $chunk) {
                DB::table('orders')->insert($chunk);
            }
            User::create(['name' => 'Șef Test', 'email' => 'admin@example.com', 'password' => self::PASSWORD, 'role' => 'admin']);
            User::create(['name' => 'Ana Test', 'email' => 'dispecer@example.com', 'password' => self::PASSWORD, 'role' => 'dispecer']);
        });
    }

    /** O firmă (creată o dată, apoi refolosită), cu domeniul <id>.localhost. */
    protected function company(string $id, string $name): Tenant
    {
        if ($tenant = Tenant::find($id)) {
            return $tenant;
        }
        $tenant = Tenant::create(['id' => $id, 'name' => $name]);
        $tenant->domains()->create(['domain' => "{$id}.localhost"]);

        return $tenant;
    }

    protected function url(string $path, string $company = 'test'): string
    {
        return "http://{$company}.localhost/" . ltrim($path, '/');
    }

    /** Utilizatorul firmei de test cu rolul dat, autentificat pentru cererile următoare. */
    protected function loginAs(string $role): User
    {
        $user = $this->tenant->run(static fn () => User::where('role', $role)->firstOrFail());
        $this->actingAs($user);

        return $user;
    }

    protected function api(string $method, string $path, array $body = []): TestResponse
    {
        return $this->json($method, $this->url($path), $body);
    }
}
