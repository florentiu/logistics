<?php

use Tests\Support\TestData;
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
        foreach (['/', 'inbound', 'inbound/docks', 'inbound/issues', 'warehouse', 'warehouse/putaway', 'warehouse/picking', 'warehouse/loading', 'warehouse/locations', 'warehouse/moves', 'orders', 'orders?method=flota&q=SRL', 'planning', 'trips', 'vehicles', 'shipments', 'settings', 'appearance', 'labels', 'history'] as $page) {
            $this->get($this->url($page))->assertOk();
        }
    }

    public function testTheShellShowsTheSectionAndItsPagesAsTabs(): void
    {
        $page = $this->get($this->url('planning'))->assertOk()->getContent();
        $bar  = self::between($page, 'id="shell"', 'id="switcher"');
        $tabs = self::between($page, 'id="tabbar"', 'id="content"');

        $this->assertStringContainsString('href="' . $this->url('orders') . '" class="shell-section" aria-current="true">Transport</a>', $bar); // secțiunea curentă
        $this->assertSame(3, substr_count($bar, 'class="shell-section"')); // Sosiri, Depozit și Transport; Administrarea e în meniul contului
        $this->assertStringContainsString('href="' . $this->url('inbound') . '" class="shell-section" aria-current="false">Sosiri</a>', $bar);
        $this->assertStringContainsString('href="' . $this->url('settings') . '" class="dropdown-item" aria-current="false">', $bar);
        $this->assertStringContainsString('Șef Test', $bar);
        foreach (['orders', 'trips', 'shipments', 'labels', 'vehicles', 'history'] as $sibling) {
            $this->assertStringContainsString('href="' . $this->url($sibling) . '" class="tab"', $tabs);
        }
        $this->assertStringContainsString('href="' . $this->url('planning') . '" class="tab" data-label="Planificare" aria-current="page"', $tabs);
        $this->assertStringContainsString('<h1 class="visually-hidden">Planificare</h1>', $tabs);

        // Administrarea are taburile ei; panoul principal nu e în nicio secțiune: are titlul, fără taburi
        $settings = self::between($this->get($this->url('settings'))->getContent(), 'id="tabbar"', 'id="content"');
        $this->assertStringContainsString('aria-label="Paginile din Administrare"', $settings);
        $this->assertStringContainsString('href="' . $this->url('appearance') . '" class="tab"', $settings);

        $home = $this->get($this->url('/'))->assertOk()->getContent();
        $this->assertStringNotContainsString('class="tab"', self::between($home, 'id="tabbar"', 'id="content"'));
        $this->assertStringContainsString('<h1 class="tabbar-title">Panou principal</h1>', $home);
        $this->assertStringNotContainsString('aria-current="true"', self::between($home, 'id="shell"', 'id="switcher"'));
    }

    public function testTheSwitcherListsEveryPageWithItsShortcut(): void
    {
        $page     = $this->get($this->url('orders'))->assertOk()->getContent();
        $switcher = self::between($page, 'id="switcher"', 'id="tabbar"');

        $this->assertStringContainsString('data-page="Panou principal" data-key="a"', $switcher);
        foreach (['inbound' => 'o', 'inbound/docks' => 'm', 'inbound/issues' => 'n', 'warehouse' => 'k', 'warehouse/putaway' => 'd', 'warehouse/picking' => 'g', 'warehouse/loading' => 'b', 'warehouse/locations' => 'l', 'warehouse/moves' => 'u', 'orders' => 'c', 'planning' => 'p', 'trips' => 'r', 'shipments' => 'e', 'labels' => 'f', 'vehicles' => 'v', 'history' => 'i', 'settings' => 's'] as $url => $key) {
            $this->assertMatchesRegularExpression('#href="' . preg_quote($this->url($url), '#') . '"[^>]* data-key="' . $key . '"#', $switcher, $url);
        }
        $this->assertStringContainsString('<kbd class="kbd">G C</kbd>', $switcher);
        $this->assertStringContainsString('href="' . $this->url('appearance') . '" data-page="Aspect" data-section="Administrare" aria-current="false">', $switcher); // fără scurtătură
        $this->assertStringContainsString('href="' . $this->url('orders') . '" data-page="Comenzi" data-section="Transport" data-key="c" aria-current="page">', $switcher);
    }

    public function testSearchFindsOrdersShipmentsAndVehicles(): void
    {
        $orders = $this->api('GET', 'api/search?q=cmd-3000')->assertOk()->json('groups');
        $this->assertSame('Comenzi', $orders[0]['title']);
        $this->assertCount(5, $orders[0]['hits']); // cel mult Search::LIMIT pe sursă
        $this->assertSame(['title', 'detail', 'hint', 'url'], array_keys($orders[0]['hits'][0]));

        $order = TestData::orders()[0];
        $exact = $this->api('GET', 'api/search?q=' . urlencode($order['number']))->json('groups.0.hits.0');
        $this->assertSame($order['number'], $exact['title']); // numărul întreg, primul
        $this->assertSame('orders?' . http_build_query(['date' => substr($order['received_at'], 0, 10), 'q' => $order['number']]), $exact['url']);
        $this->get($this->url($exact['url']))->assertOk()->assertSee($order['number']);

        $plate    = TestData::fleet()[0]['plate'];
        $vehicles = collect($this->api('GET', 'api/search?q=' . urlencode(str_replace(' ', '', strtolower($plate))))->json('groups'))->firstWhere('title', 'Vehicule');
        $this->assertSame($plate, $vehicles['hits'][0]['title']); // fără spații și cu litere mici, același număr
        $this->assertSame('vehicles?v=' . TestData::fleet()[0]['id'], $vehicles['hits'][0]['url']);

        $this->assertSame([], $this->api('GET', 'api/search?q=c')->assertOk()->json('groups'));       // sub două caractere: nimic
        $this->assertSame([], $this->api('GET', 'api/search?q[]=cmd')->assertOk()->json('groups'));   // nu e text
        $this->assertSame([], $this->api('GET', 'api/search?q=nu-exista-nicaieri')->assertOk()->json('groups'));
    }

    public function testEveryPageHasTheStatusBarWithCompanyAndVersion(): void
    {
        $this->tenant->run(static fn () => app(\Tms\Settings\SettingsStore::class)->save(
            \Tms\Settings\Settings::defaults()->withCompany(new \Tms\Settings\Company(name: 'Firma Test SRL')),
        ));

        foreach (['/', 'orders', 'planning', 'trips', 'vehicles', 'labels', 'history', 'settings', 'appearance'] as $page) {
            $html = $this->get($this->url($page))->assertOk()->getContent();
            $bar  = substr($html, (int) strpos($html, 'id="statusbar"'), 1200);
            $this->assertStringContainsString('data-ref="live"', $bar, $page); // starea vie o pune src/statusbar.js
            $this->assertStringContainsString('Firma Test SRL', $bar, $page);
            $this->assertStringContainsString('TMS ' . config('app.version'), $bar, $page);
        }
        // etapa zilei nu mai e dublată în pagini
        $this->assertStringNotContainsString('data-ref="phase"', $this->get($this->url('planning'))->getContent());
        $this->assertStringNotContainsString('data-ref="phase"', $this->get($this->url('orders'))->getContent());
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
        $this->assertSame(['settings', 'cities', 'zones', 'fleet', 'carrier'], array_keys($data));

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

    /** Bucata din pagină de la $from până la $to (o parte a layout-ului). */
    private static function between(string $html, string $from, string $to): string
    {
        $start = strpos($html, $from);
        self::assertNotFalse($start, "Lipsește {$from}");
        $end = strpos($html, $to, $start);
        self::assertNotFalse($end, "Lipsește {$to} după {$from}");

        return substr($html, $start, $end - $start);
    }
}
