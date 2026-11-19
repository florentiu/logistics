<?php

use Tests\TenantFeatureTestCase;

/**
 * Paginile și API-ul unei firme, prin HTTP, pentru un administrator autentificat.
 * Valorile le verifică testele de caracterizare; aici verificăm forma răspunsurilor.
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
        foreach (['/', 'orders', 'orders?method=flota&q=SRL', 'planning', 'trips', 'vehicles', 'settings', 'appearance', 'labels', 'history'] as $page) {
            $this->get($this->url($page))->assertOk();
        }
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
        $this->api('POST', 'api/plan/moves', ['orders' => [$order], 'target' => 'nicaieri'])->assertStatus(422);
        $moved = $this->api('POST', 'api/plan/moves', ['orders' => [$order], 'target' => 'curier'])->assertOk()->json();
        $this->assertSame(1, $moved['movesCount']);
        $this->assertSame('curier', collect($moved['orders'])->firstWhere('id', $order)['method']);
        $this->assertSame(0, $this->api('DELETE', 'api/plan/moves')->assertOk()->json('movesCount'));

        $confirmed = $this->api('POST', 'api/plan/confirm');
        $plan['totals']['neplanificat']['count'] > 0
            ? $confirmed->assertStatus(422)->assertJsonStructure(['error'])
            : $this->assertNotNull($confirmed->assertOk()->json('confirmedAt'));
    }

    public function testSettingsApi(): void
    {
        $data = $this->api('GET', 'api/settings')->assertOk()->json();
        $this->assertSame(['settings', 'cities', 'zones', 'fleet'], array_keys($data));

        $this->assertArrayHasKey('cutoff', $this->api('PUT', 'api/settings', ['cutoff' => 'x'])->assertStatus(422)->json('errors'));

        $settings                    = $data['settings'];
        $settings['company']['name'] = 'Firma Test SRL';
        $this->assertSame('Firma Test SRL', $this->api('PUT', 'api/settings', $settings)->assertOk()->json('settings.company.name'));
        $this->assertSame('', $this->api('DELETE', 'api/settings')->assertOk()->json('settings.company.name'));
    }

    public function testOrdersAndRoutesApi(): void
    {
        $this->api('GET', 'api/orders')->assertStatus(400);

        $from   = urlencode('2026-11-17 00:00:00');
        $to     = urlencode('2026-11-18 23:59:59');
        $orders = $this->api('GET', "api/orders?from={$from}&to={$to}")->assertOk()->json();
        $this->assertNotEmpty($orders);
        $this->assertSame(['number', 'received_at', 'client', 'city', 'county', 'zone', 'lat', 'lng', 'parcels', 'weight_kg', 'volume_m3', 'packages'], array_keys($orders[0]));

        $this->api('GET', 'api/routes?p=gresit')->assertStatus(400);
        $this->api('GET', 'api/routes?p=26.1,44.4;25.6,45.6')->assertStatus(503); // serverul de rutare e oprit în teste
    }

    public function testParcelsLabelsAndDeclarations(): void
    {
        $groups = $this->api('GET', 'api/parcels')->assertOk()->json('groups');
        $this->assertNotEmpty($groups);

        $order = $groups[0]['orders'][0]['id'];
        $this->assertSame(['code', 'n', 'total', 'fields'], array_keys($this->api('GET', "api/parcels/{$order}/1")->assertOk()->json()));
        $this->api('PUT', "api/parcels/{$order}/1", ['fields' => ['date' => 'ieri']])->assertStatus(422);
        $fields = $this->api('PUT', "api/parcels/{$order}/1", ['fields' => ['notes' => 'Fragil']])->assertOk()->json('fields');
        $this->assertSame('Fragil', collect($fields)->firstWhere('key', 'notes')['value']);
        $this->api('DELETE', "api/parcels/{$order}/1")->assertOk();
        $this->api('GET', 'api/parcels/CMD-99999/1')->assertNotFound();

        $this->get($this->url("labels/order/{$order}"))->assertOk();
        $this->get($this->url("labels/parcel/{$order}/1"))->assertOk();
        $this->postJson($this->url("labels/parcel/{$order}/1/preview"), ['fields' => ['notes' => 'x']])->assertOk();

        $trip = collect($this->api('GET', 'api/plan')->json('vehicles'))->first(static fn ($v) => $v['orders']);
        $this->get($this->url("labels/trip/{$trip['id']}"))->assertOk();

        $summary = $this->api('GET', "etransport/{$trip['id']}/summary")->assertOk()->json();
        $this->assertSame(['denumirea firmei', 'CUI-ul firmei', 'strada depozitului'], $summary['missingCompany']);
        $this->get($this->url("etransport/{$trip['id']}/xml/{$trip['orders'][0]['id']}"))->assertStatus(422);
        $this->api('GET', 'etransport/v9/summary')->assertNotFound();
    }
}
