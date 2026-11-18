<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;

/**
 * Paginile și API-ul unei firme, prin HTTP, pentru un administrator autentificat.
 * Datele demo sunt generate până acum, deci verificăm forma, nu valorile.
 *
 * @internal
 */
final class AppSmokeTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('admin');
    }

    public function testPagesRender(): void
    {
        foreach (['/', 'comenzi', 'comenzi?metoda=flota&q=SRL', 'planificare', 'curse', 'vehicule', 'setari', 'aspect', 'foi-colete'] as $page) {
            $this->get($this->url($page))->assertOk();
        }
    }

    public function testSimulatedOrder(): void
    {
        [$before, $last] = $this->tenant->run(static fn () => [DB::table('orders')->count(), DB::table('orders')->max('id')]);

        $this->post($this->url('comenzi/simuleaza'))->assertRedirect($this->url('comenzi'));

        $added = $this->tenant->run(static fn () => [DB::table('orders')->count(), (array) DB::table('orders')->orderByDesc('id')->first()]);
        $this->assertSame($before + 1, $added[0]);
        $this->assertSame('CMD-' . (30001 + $last), $added[1]['number']);
        $this->assertStringStartsWith("Comandă nouă {$added[1]['number']} · {$added[1]['client']}", session('message'));
    }

    public function testPlanApi(): void
    {
        $plan = $this->api('GET', 'api/plan')->assertOk()->json();
        foreach (['planDate', 'window', 'settings', 'fleet', 'zones', 'confirmedAt', 'movesCount', 'depot', 'orders', 'vehicles', 'totals', 'byZone', 'onTheWay', 'distances', 'tomorrow'] as $key) {
            $this->assertArrayHasKey($key, $plan);
        }
        $this->assertSame(['neplanificat', 'flota', 'platforma', 'curier'], array_keys($plan['totals']));
        $this->assertSame('estimate', $plan['distances']);

        $order = $plan['orders'][0]['id'];
        $this->api('POST', 'api/plan/mutari', ['orders' => [$order], 'target' => 'nicaieri'])->assertStatus(422);
        $moved = $this->api('POST', 'api/plan/mutari', ['orders' => [$order], 'target' => 'curier'])->assertOk()->json();
        $this->assertSame(1, $moved['movesCount']);
        $this->assertSame('curier', collect($moved['orders'])->firstWhere('id', $order)['method']);
        $this->assertSame(0, $this->api('DELETE', 'api/plan/mutari')->assertOk()->json('movesCount'));

        $confirmed = $this->api('POST', 'api/plan/confirmare');
        $plan['totals']['neplanificat']['count'] > 0
            ? $confirmed->assertStatus(422)->assertJsonStructure(['error'])
            : $this->assertNotNull($confirmed->assertOk()->json('confirmedAt'));
    }

    public function testSettingsApi(): void
    {
        $data = $this->api('GET', 'api/setari')->assertOk()->json();
        $this->assertSame(['settings', 'cities', 'zones', 'fleet'], array_keys($data));

        $this->assertArrayHasKey('cutoff', $this->api('PUT', 'api/setari', ['cutoff' => 'x'])->assertStatus(422)->json('errors'));

        $settings                    = $data['settings'];
        $settings['company']['name'] = 'Firma Test SRL';
        $this->assertSame('Firma Test SRL', $this->api('PUT', 'api/setari', $settings)->assertOk()->json('settings.company.name'));
        $this->assertSame('', $this->api('DELETE', 'api/setari')->assertOk()->json('settings.company.name'));
    }

    public function testOrdersAndRoutesApi(): void
    {
        $this->api('GET', 'api/comenzi')->assertStatus(400);

        $from   = urlencode(date('Y-m-d', strtotime('-1 day')) . ' 00:00:00');
        $to     = urlencode(date('Y-m-d') . ' 23:59:59');
        $orders = $this->api('GET', "api/comenzi?de_la={$from}&pana_la={$to}")->assertOk()->json();
        $this->assertNotEmpty($orders);
        $this->assertSame(['number', 'received_at', 'client', 'city', 'county', 'zone', 'lat', 'lng', 'parcels', 'weight_kg', 'volume_m3', 'packages'], array_keys($orders[0]));

        $this->api('GET', 'api/rute?p=gresit')->assertStatus(400);
        $this->api('GET', 'api/rute?p=26.1,44.4;25.6,45.6')->assertStatus(503); // serverul de rutare e oprit în teste
    }

    public function testParcelsLabelsAndDeclarations(): void
    {
        $groups = $this->api('GET', 'api/colete')->assertOk()->json('groups');
        $this->assertNotEmpty($groups);

        $order = $groups[0]['orders'][0]['id'];
        $this->assertSame(['code', 'n', 'total', 'fields'], array_keys($this->api('GET', "api/colete/{$order}/1")->assertOk()->json()));
        $this->api('PUT', "api/colete/{$order}/1", ['fields' => ['date' => 'ieri']])->assertStatus(422);
        $fields = $this->api('PUT', "api/colete/{$order}/1", ['fields' => ['notes' => 'Fragil']])->assertOk()->json('fields');
        $this->assertSame('Fragil', collect($fields)->firstWhere('key', 'notes')['value']);
        $this->api('DELETE', "api/colete/{$order}/1")->assertOk();
        $this->api('GET', 'api/colete/CMD-99999/1')->assertNotFound();

        $this->get($this->url("etichete/comanda/{$order}"))->assertOk();
        $this->get($this->url("colet/{$order}/1"))->assertOk();
        $this->postJson($this->url("colet/{$order}/1/previzualizare"), ['fields' => ['notes' => 'x']])->assertOk();

        $trip = collect($this->api('GET', 'api/plan')->json('vehicles'))->first(static fn ($v) => $v['orders']);
        $this->get($this->url("etichete/cursa/{$trip['id']}"))->assertOk();

        $summary = $this->api('GET', "etransport/{$trip['id']}/rezumat")->assertOk()->json();
        $this->assertSame(['denumirea firmei', 'CUI-ul firmei', 'strada depozitului'], $summary['missingCompany']);
        $this->get($this->url("etransport/{$trip['id']}/xml/{$trip['orders'][0]['id']}"))->assertStatus(422);
        $this->api('GET', 'etransport/v9/rezumat')->assertNotFound();
    }
}
