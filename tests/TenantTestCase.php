<?php

namespace Tests;

use App\Modules\Modules;
use Illuminate\Foundation\Testing\DatabaseMigrations;
use Illuminate\Support\Facades\DB;

/**
 * Teste pe tabelele unei firme (migrările comune și ale modulelor), direct pe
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
        return ['--path' => app(Modules::class)->migrationPaths(database_path('migrations/tenant')), '--realpath' => true, '--drop-views' => false, '--drop-types' => false];
    }
}
