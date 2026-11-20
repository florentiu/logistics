<?php

use Illuminate\Support\Facades\DB;
use Tests\Support\TestData;
use Tests\TenantFeatureTestCase;
use Tms\ETransport\ETransport;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanService;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;

/**
 * Ce e de rezolvat (GET /api/attention), din datele reale ale firmei de test: planul
 * de azi, expedierile și e-Transport. Cele critice vin primele; după termen totul e
 * critic; un plan confirmat nu mai are nimic de rezolvat.
 *
 * @internal
 */
final class AttentionTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
    }

    public function testUnplannedOrdersAreForTodayAndBecomeCriticalNearTheDeadline(): void
    {
        $open = $this->api('GET', 'api/plan')->json('totals.neplanificat.count');
        $this->assertGreaterThan(0, $open, 'datele fixe au comenzi neplanificate la 17:00');

        $item = $this->item('planning.unplanned');
        $this->assertSame(['warning', $open === 1 ? 'O comandă neplanificată' : "{$open} comenzi neplanificate", 'Planul de azi se confirmă până la 19:00.', 'planning'], [$item['severity'], $item['title'], $item['detail'], $item['url']]);
        $this->assertNull($this->item('planning.deadline')); // mai sunt două ore

        $this->at('2026-11-18 18:30:00');
        $this->assertSame('critical', $this->item('planning.unplanned')['severity']);
        $this->assertSame(['critical', 'Mai sunt 30 min.'], [$this->item('planning.deadline')['severity'], $this->item('planning.deadline')['detail']]);

        $this->at('2026-11-18 19:30:00');
        $this->assertSame(['Planul de azi nu e confirmat', 'Termenul a fost la 19:00.'], [$this->item('planning.deadline')['title'], $this->item('planning.deadline')['detail']]);
    }

    public function testAConfirmedPlanHasNothingLeft(): void
    {
        $plan = $this->api('GET', 'api/plan')->json();
        $open = array_column(array_filter($plan['orders'], static fn (array $o) => $o['method'] === 'neplanificat'), 'id');
        $this->api('POST', 'api/plan/moves', ['orders' => $open, 'target' => 'curier'])->assertOk();
        $this->api('POST', 'api/plan/confirm')->assertOk();

        $keys = array_column($this->api('GET', 'api/attention')->json('items'), 'key');
        $this->assertSame([], array_values(array_filter($keys, static fn (string $k) => str_starts_with($k, 'planning.'))));
    }

    public function testShipmentsThatNeedSomeoneComeFirstAndAreCounted(): void
    {
        $this->shipment('CMD-30001', '2026-11-18', 'issue', '2026-11-18 11:00:00', note: 'Destinatar absent');
        $this->shipment('CMD-30002', '2026-11-17', 'ready', '2026-11-17 18:30:00');
        $this->shipment('CMD-30003', '2026-11-18', 'ready', '2026-11-18 16:30:00');     // de azi: AWB-ul vine diseară
        $this->shipment('CMD-30004', '2026-11-13', 'in_transit', '2026-11-14 10:00:00'); // fără veste de patru zile
        $this->shipment('CMD-30005', '2026-11-12', 'returned', '2026-11-17 10:00:00');
        $this->shipment('CMD-30006', '2026-11-10', 'returned', '2026-11-12 10:00:00');   // demult: nu mai e în listă

        $data  = $this->api('GET', 'api/attention')->assertOk()->json();
        $items = array_column($data['items'], null, 'key');

        $this->assertSame(['critical', 'O expediere cu problemă', 'Ultima: Destinatar absent (CMD-30001).', 'shipments?status=issue'], array_values(array_intersect_key($items['shipping.issue'], array_flip(['severity', 'title', 'detail', 'url']))));
        $this->assertSame(['warning', 'O expediere fără AWB', 'Din planurile zilelor trecute; cea mai veche din 17.11.'], [$items['shipping.unbooked']['severity'], $items['shipping.unbooked']['title'], $items['shipping.unbooked']['detail']]);
        $this->assertSame('O expediere fără veste de 3 zile', $items['shipping.silent']['title']);
        $this->assertSame(['info', 'O expediere întoarsă'], [$items['shipping.returned']['severity'], $items['shipping.returned']['title']]);

        // cele critice întâi, apoi cele de azi, apoi cele de urmărit; numărate pe gravitate
        $severities = array_column($data['items'], 'severity');
        $ordered    = [];
        $counts     = ['critical' => 0, 'warning' => 0, 'info' => 0];
        foreach (array_keys($counts) as $severity) {
            $same               = array_values(array_filter($severities, static fn (string $s) => $s === $severity));
            $ordered            = [...$ordered, ...$same];
            $counts[$severity]  = count($same);
        }
        $this->assertSame($ordered, $severities);
        $this->assertSame($counts, $data['counts']);
    }

    public function testMissingCompanyDataBlocksTodaysDeclarationsOnlyWhenThereAreSome(): void
    {
        $required = $this->tenant->run(static function () {
            $count = 0;
            foreach (app(PlanService::class)->plan()->plan->trips as $trip) {
                $count += count(array_filter($trip->stops, static fn (PlannedOrder $s) => ETransport::isRequired($s->order)));
            }

            return $count;
        });
        $item = $this->item('etransport.company');
        $this->assertSame($required > 0, $item !== null, "{$required} livrări de azi cer declarație");
        if ($item !== null) {
            $this->assertSame(['warning', 'settings'], [$item['severity'], $item['url']]);
            $this->assertStringContainsString('CUI-ul firmei', $item['detail']);
        }

        $this->tenant->run(static fn () => app(SettingsStore::class)->save(app(SettingsStore::class)->load()->withCompany(TestData::company())));
        $this->assertNull($this->item('etransport.company'));
    }

    public function testTheHomePageAndTheShellHaveTheList(): void
    {
        $home = $this->get($this->url('/'))->assertOk()->getContent();
        $this->assertStringContainsString('data-module="attention"', $home);
        $this->assertStringContainsString('data-attention', $home);

        $orders = $this->get($this->url('orders'))->assertOk()->getContent();
        $this->assertStringContainsString('data-attention', $orders);                 // excepțiile: pe orice pagină
        $this->assertStringNotContainsString('data-module="attention"', $orders);     // lista mare: doar pe panou
    }

    /** @return array<string, string>|null elementul cu cheia dată, dacă e în listă */
    private function item(string $key): ?array
    {
        return collect($this->api('GET', 'api/attention')->assertOk()->json('items'))->firstWhere('key', $key);
    }

    private function at(string $now): void
    {
        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable($now)));
    }

    private function shipment(string $order, string $planDate, string $status, string $updatedAt, string $note = ''): void
    {
        $this->tenant->run(static function () use ($order, $planDate, $status, $updatedAt, $note) {
            $id = DB::table('shipments')->insertGetId(['order_number' => $order, 'plan_date' => $planDate, 'carrier_id' => 'curier', 'status' => $status, 'awb' => $status === 'ready' ? null : "AWB{$order}", 'parcels' => 1, 'created_at' => "{$planDate} 18:30:00", 'updated_at' => $updatedAt]);
            DB::table('shipment_events')->insert(['shipment_id' => $id, 'at' => $updatedAt, 'status' => $status, 'note' => $note, 'source' => 'carrier']);
        });
    }
}
