<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;

/**
 * Expedieri prin HTTP: confirmarea planului face expedierile, pagina le arată pe
 * stări, iar AWB-ul și stările trec doar pe drumurile permise.
 *
 * @internal
 */
final class ShipmentsTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
    }

    public function testConfirmingThePlanFillsTheStatusMenu(): void
    {
        $this->get($this->url('shipments'))->assertOk()->assertSee('Nicio expediere încă');

        $couriers = $this->confirmPlan();
        $page     = $this->get($this->url('shipments'))->assertOk();
        $page->assertSeeInOrder(['Toate', (string) $couriers, 'De expediat', (string) $couriers, 'AWB generat', '0']);
        $this->get($this->url('shipments?status=in_transit'))->assertOk()->assertSee('Nicio expediere pentru filtrele alese.');
        $this->assertSame($couriers, $this->tenant->run(static fn () => DB::table('shipments')->where('status', 'ready')->count()));
    }

    public function testAwbAndStatusFollowTheAllowedPaths(): void
    {
        $this->confirmPlan();
        [$id, $order] = $this->tenant->run(static fn () => array_values((array) DB::table('shipments')->orderBy('id')->first(['id', 'order_number'])));

        $this->api('POST', "api/shipments/{$id}/status", ['status' => 'delivered'])->assertStatus(422)->assertJsonFragment(['error' => 'Din „De expediat” nu se poate trece în „Livrată”.']);
        $this->api('PUT', "api/shipments/{$id}/awb", ['awb' => 'x'])->assertStatus(422);
        $this->api('PUT', "api/shipments/{$id}/awb", ['awb' => 'gls-123456'])->assertOk()->assertJsonPath('shipment.status', 'booked')->assertJsonPath('shipment.awb', 'GLS-123456');
        $this->api('POST', "api/shipments/{$id}/status", ['status' => 'issue', 'note' => 'Adresă greșită'])->assertOk()->assertJsonPath('shipment.status', 'issue');
        $this->api('POST', "api/shipments/{$id}/status", ['status' => 'nimic'])->assertStatus(422);
        $this->api('PUT', 'api/shipments/999999/awb', ['awb' => 'GLS-1'])->assertStatus(422);

        $events = $this->api('GET', "api/shipments/{$id}/events")->assertOk()->json('events');
        $this->assertSame(['De expediat', 'AWB generat', 'Problemă'], array_column($events, 'status'));
        $this->assertSame('Adresă greșită', $events[2]['note']);

        $this->get($this->url('shipments?status=issue'))->assertOk()->assertSee($order)->assertSee('GLS-123456');
        $this->get($this->url("history?q={$order}"))->assertOk()->assertSee('AWB introdus')->assertSee('AWB generat → Problemă · Adresă greșită')->assertSee('Ana Test');
    }

    public function testWithoutTheModuleThereAreNoShipments(): void
    {
        $this->artisan('tms:module', ['firma' => 'test', '--opreste' => ['shipping']])->assertSuccessful();
        tenancy()->end();

        $this->confirmPlan();
        $this->get($this->url('shipments'))->assertNotFound();
        $this->assertSame(0, $this->tenant->run(static fn () => DB::table('shipments')->count())); // observatorul tace
    }

    /** Neplanificatele la curier, apoi confirmă; întoarce câte comenzi pleacă prin transportatori. */
    private function confirmPlan(): int
    {
        $plan = $this->api('GET', 'api/plan')->json();
        $open = array_column(array_filter($plan['orders'], static fn ($o) => $o['method'] === 'neplanificat'), 'id');
        if ($open) {
            $this->api('POST', 'api/plan/moves', ['orders' => array_values($open), 'target' => 'curier'])->assertOk();
        }
        $confirmed = $this->api('POST', 'api/plan/confirm')->assertOk()->json();

        return count(array_filter($confirmed['orders'], static fn ($o) => ! in_array($o['method'], ['flota', 'neplanificat'], true)));
    }
}
