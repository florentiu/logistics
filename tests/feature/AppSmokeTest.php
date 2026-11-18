<?php

use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use CodeIgniter\Test\FeatureTestTrait;
use Tests\Support\TmsUsers;
use Tms\Demo\DemoData;

/**
 * Paginile și API-ul răspund (prin HTTP, cu routerul și controllerele reale),
 * pentru un administrator autentificat. Datele demo sunt generate până acum,
 * deci verificăm forma, nu valorile.
 *
 * @internal
 */
final class AppSmokeTest extends CIUnitTestCase
{
    use DatabaseTestTrait;
    use FeatureTestTrait;
    use TmsUsers;

    protected function setUp(): void
    {
        $this->freshAuth();
        parent::setUp();
        $this->db->table('vehicles')->insertBatch(DemoData::FLEET);
        foreach (array_chunk(DemoData::orders(7), 100) as $chunk) {
            $this->db->table('orders')->insertBatch($chunk);
        }
        $this->loginAs('admin');
    }

    private function json(string $method, string $path, array $body = []): array
    {
        $response = $this->withBodyFormat('json')->call($method, $path, $body);

        return [$response->response()->getStatusCode(), json_decode($response->getJSON() ?: 'null', true)];
    }

    public function testPagesRender(): void
    {
        foreach (['/', 'comenzi', 'comenzi?metoda=flota&q=SRL', 'planificare', 'curse', 'vehicule', 'setari', 'aspect', 'foi-colete'] as $page) {
            $this->get($page)->assertStatus(200);
        }
    }

    public function testSimulatedOrder(): void
    {
        $before = $this->db->table('orders')->countAllResults();
        $last   = $this->db->table('orders')->selectMax('id')->get()->getRowArray()['id'];

        $response = $this->post('comenzi/simuleaza');

        $this->assertTrue($response->isRedirect());
        $this->assertSame($before + 1, $this->db->table('orders')->countAllResults());
        $added = $this->db->table('orders')->orderBy('id', 'DESC')->get(1)->getRowArray();
        $this->assertSame('CMD-' . (30001 + $last), $added['number']);
        $this->assertStringStartsWith("Comandă nouă {$added['number']} · {$added['client']}", session()->getFlashdata('message'));
    }

    public function testPlanApi(): void
    {
        [$status, $plan] = $this->json('GET', 'api/plan');
        $this->assertSame(200, $status);
        foreach (['planDate', 'window', 'settings', 'fleet', 'zones', 'confirmedAt', 'movesCount', 'depot', 'orders', 'vehicles', 'totals', 'byZone', 'onTheWay', 'distances', 'tomorrow'] as $key) {
            $this->assertArrayHasKey($key, $plan);
        }
        $this->assertSame(['neplanificat', 'flota', 'platforma', 'curier'], array_keys($plan['totals']));
        $this->assertSame('estimate', $plan['distances']);

        $order = $plan['orders'][0]['id'];
        [$status] = $this->json('POST', 'api/plan/mutari', ['orders' => [$order], 'target' => 'nicaieri']);
        $this->assertSame(422, $status);

        [$status, $moved] = $this->json('POST', 'api/plan/mutari', ['orders' => [$order], 'target' => 'curier']);
        $this->assertSame(200, $status);
        $this->assertSame(1, $moved['movesCount']);
        $this->assertSame('curier', current(array_filter($moved['orders'], static fn ($o) => $o['id'] === $order))['method']);

        [$status, $cleared] = $this->json('DELETE', 'api/plan/mutari');
        $this->assertSame(200, $status);
        $this->assertSame(0, $cleared['movesCount']);

        [$status, $confirmed] = $this->json('POST', 'api/plan/confirmare');
        $plan['totals']['neplanificat']['count'] > 0
            ? $this->assertSame([422, true], [$status, isset($confirmed['error'])])
            : $this->assertSame([200, true], [$status, $confirmed['confirmedAt'] !== null]);
    }

    public function testSettingsApi(): void
    {
        [$status, $data] = $this->json('GET', 'api/setari');
        $this->assertSame(200, $status);
        $this->assertSame(['settings', 'cities', 'zones', 'fleet'], array_keys($data));

        [$status, $invalid] = $this->json('PUT', 'api/setari', ['cutoff' => 'x']);
        $this->assertSame(422, $status);
        $this->assertArrayHasKey('cutoff', $invalid['errors']);

        $settings                    = $data['settings'];
        $settings['company']['name'] = 'Firma Test SRL';
        [$status, $saved]            = $this->json('PUT', 'api/setari', $settings);
        $this->assertSame(200, $status);
        $this->assertSame('Firma Test SRL', $saved['settings']['company']['name']);

        [$status, $reset] = $this->json('DELETE', 'api/setari');
        $this->assertSame(200, $status);
        $this->assertSame('', $reset['settings']['company']['name']);
    }

    public function testOrdersAndRoutesApi(): void
    {
        [$status] = $this->json('GET', 'api/comenzi');
        $this->assertSame(400, $status);

        $from = date('Y-m-d', strtotime('-1 day')) . ' 00:00:00';
        $to   = date('Y-m-d') . ' 23:59:59';
        [$status, $orders] = $this->json('GET', 'api/comenzi?de_la=' . urlencode($from) . '&pana_la=' . urlencode($to));
        $this->assertSame(200, $status);
        $this->assertNotEmpty($orders);
        $this->assertSame(['number', 'received_at', 'client', 'city', 'county', 'zone', 'lat', 'lng', 'parcels', 'weight_kg', 'volume_m3', 'packages'], array_keys($orders[0]));

        $this->assertSame(400, $this->json('GET', 'api/rute?p=gresit')[0]);
        $this->assertSame(503, $this->json('GET', 'api/rute?p=26.1,44.4;25.6,45.6')[0]); // serverul de rutare e oprit în teste
    }

    public function testParcelsLabelsAndDeclarations(): void
    {
        [$status, $parcels] = $this->json('GET', 'api/colete');
        $this->assertSame(200, $status);
        $this->assertNotEmpty($parcels['groups']);

        $order = $parcels['groups'][0]['orders'][0]['id'];
        [$status, $parcel] = $this->json('GET', "api/colete/{$order}/1");
        $this->assertSame(200, $status);
        $this->assertSame(['code', 'n', 'total', 'fields'], array_keys($parcel));

        $this->assertSame(422, $this->json('PUT', "api/colete/{$order}/1", ['fields' => ['date' => 'ieri']])[0]);
        [$status, $edited] = $this->json('PUT', "api/colete/{$order}/1", ['fields' => ['notes' => 'Fragil']]);
        $this->assertSame(200, $status);
        $this->assertSame('Fragil', current(array_filter($edited['fields'], static fn ($f) => $f['key'] === 'notes'))['value']);
        $this->assertSame(200, $this->json('DELETE', "api/colete/{$order}/1")[0]);
        $this->assertSame(404, $this->json('GET', 'api/colete/CMD-99999/1')[0]);

        $this->get("etichete/comanda/{$order}")->assertStatus(200);
        $this->get("colet/{$order}/1")->assertStatus(200);
        $this->withBodyFormat('json')->post("colet/{$order}/1/previzualizare", ['fields' => ['notes' => 'x']])->assertStatus(200);

        [$status, $plan] = $this->json('GET', 'api/plan');
        $trip = current(array_filter($plan['vehicles'], static fn ($v) => $v['orders']));
        $this->get("etichete/cursa/{$trip['id']}")->assertStatus(200);

        [$status, $summary] = $this->json('GET', "etransport/{$trip['id']}/rezumat");
        $this->assertSame(200, $status);
        $this->assertSame(['denumirea firmei', 'CUI-ul firmei', 'strada depozitului'], $summary['missingCompany']);
        $this->get("etransport/{$trip['id']}/xml/{$trip['orders'][0]['id']}")->assertStatus(422);
        $this->assertSame(404, $this->json('GET', 'etransport/v9/rezumat')[0]);
    }
}
