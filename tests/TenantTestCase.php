<?php

namespace Tests;

use Illuminate\Foundation\Testing\DatabaseMigrations;
use Illuminate\Support\Facades\DB;

/**
 * Teste pe tabelele unei firme (migrările din database/migrations/tenant), direct pe
 * o bază PostgreSQL de test (tms_testing_core), fără domenii și fără HTTP. Baza se
 * recreează la fiecare test, ca numerotarea (id-urile) să pornească mereu de la 1,
 * ca în referințe.
 */
abstract class TenantTestCase extends TestCase
{
    use DatabaseMigrations;

    protected function beforeRefreshingDatabase()
    {
        config(['database.connections.pgsql.database' => 'tms_testing_core']);
        DB::purge('pgsql');
    }

    protected function migrateFreshUsing()
    {
        return ['--path' => 'database/migrations/tenant', '--drop-views' => false, '--drop-types' => false];
    }
}
