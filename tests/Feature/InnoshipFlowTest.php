<?php

use Illuminate\Http\Client\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Http;
use Tests\TenantFeatureTestCase;

/**
 * Integrarea Innoship cap-coadă, prin HTTP, cu Innoship simulat (Http::fake): cheia
 * API se păstrează criptată, AWB-ul și eticheta vin de la Innoship, iar stările prin
 * urmărire, prin webhook și prin comanda periodică.
 *
 * @internal
 */
final class InnoshipFlowTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('admin');
        Http::fake([
            'api.innoship.com/api/Order'   => Http::response(['courierShipmentId' => '987654321', 'courier' => 3, 'trackPageUrl' => 'https://track.test/987654321'], 201),
            'api.innoship.com/api/Label/*' => Http::response('%PDF-1.4 eticheta', 200, ['Content-Type' => 'application/pdf']),
            'query.innoship.com/*'         => Http::response([['shipmentAwb' => '987654321', 'currentStatusId' => 20, 'currentStatus' => 'In Transit']], 200),
        ]);
    }

    public function testTheApiKeyIsKeptEncryptedAndNeverSentBack(): void
    {
        $settings = $this->innoshipSettings();
        unset($settings['carriers'][1]['apiKey']);
        $this->api('PUT', 'api/settings', $settings)->assertStatus(422)->assertJsonPath('errors', ['carriers.1.apiKey' => 'Pune cheia API de la Innoship.']);

        $response = $this->api('PUT', 'api/settings', $this->innoshipSettings())->assertOk();
        $this->assertTrue($response->json('carrier.apiKeys.curier'));
        $this->assertStringNotContainsString('cheie-secreta', $response->getContent());

        $stored = $this->tenant->run(static fn () => DB::table('settings')->pluck('value', 'name')->all());
        $this->assertStringNotContainsString('cheie-secreta', implode(' ', $stored));          // nici în setări, nici necriptată
        $this->assertSame(['location' => 'DEP-1', 'serviceId' => 1], json_decode($stored['planning'], true)['carriers'][1]['options']);

        // fără cheie nouă, cea salvată rămâne
        $this->api('PUT', 'api/settings', array_replace_recursive($this->innoshipSettings(), ['carriers' => [1 => ['apiKey' => '']]]))->assertOk();
    }

    public function testAwbLabelAndStatusesComeFromInnoship(): void
    {
        $this->api('PUT', 'api/settings', $this->innoshipSettings())->assertOk();
        $id = $this->confirmedCurierShipment();

        $this->api('POST', "api/shipments/{$id}/generate")->assertOk()->assertJsonPath('shipment.awb', '987654321')->assertJsonPath('shipment.trackingUrl', 'https://track.test/987654321');
        Http::assertSent(static fn (Request $r) => str_ends_with($r->url(), '/api/Order') && $r->hasHeader('X-Api-Key', 'cheie-secreta') && $r['externalClientLocation'] === 'DEP-1');
        $this->get($this->url('shipments'))->assertOk()->assertSee('https://track.test/987654321')->assertSee('Etichetă');

        $label = $this->get($this->url("shipments/{$id}/label"))->assertOk();
        $this->assertSame(['application/pdf', '%PDF-1.4 eticheta'], [$label->headers->get('Content-Type'), $label->getContent()]);

        $this->api('POST', 'api/shipments/track')->assertOk()->assertJsonPath('changed', 1);
        $this->assertSame('in_transit', $this->statusOf($id));

        // webhook: tokenul firmei; cu altul, 404
        $webhook = $this->api('GET', 'api/shipments/webhooks')->assertOk()->json('innoship');
        $this->postJson(str_replace('/webhooks/innoship/', '/webhooks/innoship/x', $webhook), [])->assertNotFound();
        $this->postJson($webhook, [['shipmentAwb' => '987654321', 'currentStatusId' => 100, 'currentStatus' => 'Delivered']])->assertOk()->assertJsonPath('changed', 1);
        $this->assertSame('delivered', $this->statusOf($id));
        $this->postJson($webhook, [['shipmentAwb' => '987654321', 'currentStatusId' => 20]])->assertOk()->assertJsonPath('changed', 0); // după livrare, nimic înapoi
    }

    public function testThePeriodicCheckRunsForEveryCompanyWithTheModule(): void
    {
        $this->api('PUT', 'api/settings', $this->innoshipSettings())->assertOk();
        $id = $this->confirmedCurierShipment();
        $this->api('POST', "api/shipments/{$id}/generate")->assertOk();

        $this->artisan('tms:urmarire', ['firma' => 'test'])->expectsOutput('test: 1 expedieri cu stare nouă')->assertSuccessful();
        $this->assertSame('in_transit', $this->statusOf($id));
        $this->artisan('tms:urmarire', ['firma' => 'nu-exista'])->assertFailed();
    }

    /** @return array<string, mixed> setările implicite, cu „curier” legat de Innoship */
    private function innoshipSettings(): array
    {
        $settings                    = $this->api('GET', 'api/settings')->json('settings');
        $settings['company']['name'] = 'Firma Test SRL';
        $settings['carriers'][1]     = ['integration' => 'innoship', 'apiKey' => 'cheie-secreta', 'options' => ['location' => 'DEP-1', 'courierId' => '', 'serviceId' => '1']] + $settings['carriers'][1];

        return $settings;
    }

    /** Comenzile au telefon (din ERP), planul e confirmat; întoarce o expediere la „curier”. */
    private function confirmedCurierShipment(): int
    {
        $this->tenant->run(static fn () => DB::table('orders')->update(['phone' => '0722000000']));
        $plan = $this->api('GET', 'api/plan')->json();
        $open = array_values(array_column(array_filter($plan['orders'], static fn ($o) => $o['method'] === 'neplanificat'), 'id'));
        if ($open) {
            $this->api('POST', 'api/plan/moves', ['orders' => $open, 'target' => 'curier'])->assertOk();
        }
        $this->api('POST', 'api/plan/confirm')->assertOk();

        return (int) $this->tenant->run(static fn () => DB::table('shipments')->where('carrier_id', 'curier')->orderBy('id')->value('id'));
    }

    private function statusOf(int $id): string
    {
        return (string) $this->tenant->run(static fn () => DB::table('shipments')->where('id', $id)->value('status'));
    }
}
