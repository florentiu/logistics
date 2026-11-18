<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;

/**
 * Firmele sunt separate: fiecare are baza ei. Contul unei firme nu intră în alta,
 * iar o firmă nu vede datele alteia.
 *
 * @internal
 */
final class CompanyIsolationTest extends TenantFeatureTestCase
{
    public function testEachCompanyHasItsOwnDatabaseAndAccounts(): void
    {
        $other = $this->company('test2', 'Altă Firmă SRL');
        $other->run(static fn () => DB::table('orders')->delete());

        $this->assertNotSame($this->tenant->database()->getName(), $other->database()->getName());

        // contul firmei „test” nu există în „test2”
        $this->post($this->url('login', 'test2'), ['email' => 'admin@example.com', 'password' => self::PASSWORD])
            ->assertSessionHasErrors('email');
        $this->assertGuest();

        // aceeași cerere, pe fiecare firmă: datele ei
        $this->assertGreaterThan(0, $this->tenant->run(static fn () => DB::table('orders')->count()));
        $this->assertSame(0, $other->run(static fn () => DB::table('orders')->count()));
    }
}
