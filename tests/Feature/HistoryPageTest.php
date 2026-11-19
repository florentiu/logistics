<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;

/**
 * Istoricul prin HTTP: acțiunile din plan și de pe foi rămân scrise pe numele
 * utilizatorului autentificat, la ora ceasului, și se văd pe pagina Istoric.
 *
 * @internal
 */
final class HistoryPageTest extends TenantFeatureTestCase
{
    public function testActionsAreKeptOnTheUserWhoDidThemAndShownByDay(): void
    {
        $user  = $this->loginAs('dispecer');
        $order = $this->api('GET', 'api/plan')->json('orders.0.id');

        $this->api('POST', 'api/plan/moves', ['orders' => [$order], 'target' => 'vehicle:v2'])->assertOk();
        $this->api('PUT', "api/parcels/{$order}/1", ['fields' => ['notes' => 'Fragil']])->assertOk();

        $rows = $this->tenant->run(static fn () => DB::table('history')->orderBy('id')->get(['at', 'user_id', 'user_name', 'action', 'subject'])->map(static fn ($r) => (array) $r)->all());
        $this->assertSame([
            ['at' => '2026-11-18 17:00:00', 'user_id' => $user->id, 'user_name' => 'Ana Test', 'action' => 'plan.move', 'subject' => $order],
            ['at' => '2026-11-18 17:00:00', 'user_id' => $user->id, 'user_name' => 'Ana Test', 'action' => 'label.corrected', 'subject' => "{$order}-01"],
        ], $rows);

        $this->get($this->url('history'))->assertOk()
            ->assertSeeInOrder(['Foaie corectată', "{$order}-01", 'Observații: — → Fragil', 'Mutare', $order, 'Propunerea automată → Mașina B 02 TMS'])
            ->assertSee('Ana Test');
        $this->get($this->url("history?q={$order}-01"))->assertOk()->assertSee('Foaie corectată')->assertDontSee('Mutare');
        $this->get($this->url('history?date=2026-11-17'))->assertOk()->assertSee('Nicio acțiune în ziua aleasă.');
    }
}
