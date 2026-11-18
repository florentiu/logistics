<?php

namespace Tests;

use Illuminate\Foundation\Testing\DatabaseMigrations;

/**
 * Teste pe tabelele unei firme (migrările din database/migrations/tenant), pe baza
 * de test (PostgreSQL, ca în producție). Baza se recreează la fiecare test, ca
 * numerotarea (id-urile) să pornească mereu de la 1, ca în referințe.
 */
abstract class TenantTestCase extends TestCase
{
    use DatabaseMigrations;

    protected function migrateFreshUsing()
    {
        return ['--path' => 'database/migrations/tenant', '--drop-views' => false, '--drop-types' => false];
    }
}
