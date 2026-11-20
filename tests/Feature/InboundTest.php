<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalRepository;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;

/**
 * Sosirile, prin HTTP, pe firma de test (ceasul la 18.11, 17:00): paginile, pașii unui
 * camion (poartă, rampă, recepție cu diferențe, plecare, lămurire), regulile rampelor,
 * istoricul, căutarea și ce apare la „De rezolvat”.
 *
 * @internal
 */
final class InboundTest extends TenantFeatureTestCase
{
    protected function setUp(): void
    {
        parent::setUp();
        $this->loginAs('dispecer');
    }

    public function testATruckGoesFromGateToDepartureAndItsDifferencesGetResolved(): void
    {
        $id = $this->announce('AVZ-7781', '16:00', dock: 2);
        $this->assertStringContainsString('AVZ-7781', $this->get($this->url('inbound'))->assertOk()->getContent());

        $this->api('POST', "api/arrivals/{$id}/check-in", ['plate' => 'b 214 mkd'])->assertOk()->assertJson(['arrival' => ['status' => 'at_gate', 'plate' => 'B 214 MKD']]);
        $this->api('POST', "api/arrivals/{$id}/dock", ['dock' => 9])->assertStatus(422)->assertJson(['error' => 'Depozitul are rampele 1–4.']);
        $this->api('POST', "api/arrivals/{$id}/dock", ['dock' => 2])->assertOk()->assertJson(['arrival' => ['status' => 'unloading', 'dock' => 2]]);

        // pagina de recepție are câmpuri doar cât se descarcă
        $page = $this->get($this->url("inbound/receive/{$id}"))->assertOk()->getContent();
        $this->assertStringContainsString('name="received"', $page);

        $this->api('POST', "api/arrivals/{$id}/receive", ['lines' => ['SKU-1' => ['received' => 'multe']]])->assertStatus(422);
        $this->api('POST', "api/arrivals/{$id}/receive", ['lines' => ['SKU-1' => ['received' => 96, 'damaged' => 0]]])->assertStatus(422); // lipsește un produs
        $this->api('POST', "api/arrivals/{$id}/receive", ['lines' => ['SKU-1' => ['received' => 90, 'damaged' => 2], 'SKU-2' => ['received' => 30, 'damaged' => 0]]])
            ->assertOk()->assertJson(['arrival' => ['status' => 'received', 'issues' => 1]]);
        $this->assertStringNotContainsString('name="received"', $this->get($this->url("inbound/receive/{$id}"))->getContent());

        $this->api('POST', "api/arrivals/{$id}/depart")->assertOk()->assertJson(['arrival' => ['status' => 'departed']]);
        $this->api('POST', "api/arrivals/{$id}/cancel")->assertStatus(422);

        $issues = $this->get($this->url('inbound/issues'))->assertOk()->getContent();
        $this->assertStringContainsString('lipsă 6 BUC, deteriorat 2 BUC', $issues);
        $this->api('POST', "api/arrivals/{$id}/resolve", ['note' => 'x'])->assertStatus(422);
        $this->api('POST', "api/arrivals/{$id}/resolve", ['note' => 'Furnizorul trimite diferența'])->assertOk();
        $this->assertStringNotContainsString('AVZ-7781', $this->get($this->url('inbound/issues'))->getContent());

        // fiecare pas, în istoric, pe numele dispecerului
        $this->assertSame(
            ['arrival.checked_in', 'arrival.docked', 'arrival.received', 'arrival.departed', 'arrival.resolved'],
            $this->tenant->run(static fn () => DB::table('history')->where('subject', 'AVZ-7781')->orderBy('id')->pluck('action')->all()),
        );
        $this->assertStringContainsString('Tricouri din bumbac: lipsă 6 BUC, deteriorat 2 BUC', $this->get($this->url('history?date=2026-11-18&q=AVZ-7781'))->getContent());
    }

    public function testADockTakesOneTruckAtATime(): void
    {
        $first  = $this->announce('AVZ-1', '15:00', dock: 1);
        $second = $this->announce('AVZ-2', '15:00', dock: 1);
        foreach ([$first, $second] as $id) {
            $this->api('POST', "api/arrivals/{$id}/check-in", ['plate' => 'B 1 ABC'])->assertOk();
        }
        $this->api('POST', "api/arrivals/{$first}/dock", ['dock' => 1])->assertOk();
        $this->api('POST', "api/arrivals/{$second}/dock", ['dock' => 1])->assertStatus(422)->assertJsonPath('error', 'La rampa 1 se descarcă AVZ-1 (Textil Prod SRL). Alege altă rampă.');
        $this->api('POST', "api/arrivals/{$second}/dock", ['dock' => 3])->assertOk();

        $missing = $second + 1; // id-urile cresc mereu: următorul nu există încă
        $this->api('POST', "api/arrivals/{$missing}/depart")->assertNotFound();
        $this->get($this->url("inbound/receive/{$missing}"))->assertNotFound();
    }

    public function testLateTrucksWaitingTrucksAndDifferencesNeedSomeone(): void
    {
        $this->announce('AVZ-LATE', '16:30', dock: 1);       // 30 min întârziere la 17:00
        $this->announce('AVZ-SOON', '16:50', dock: 2);       // 10 min: încă în toleranță
        $waiting = $this->announce('AVZ-GATE', '16:00', dock: 3);
        $this->at('16:20');
        $this->api('POST', "api/arrivals/{$waiting}/check-in", ['plate' => 'CJ 40 LGT'])->assertOk();
        $this->at('17:00');

        $items = array_column($this->api('GET', 'api/attention')->assertOk()->json('items'), null, 'key');
        $this->assertSame(['critical', 'AVZ-LATE întârzie 30 min', 'inbound?date=2026-11-18&status=scheduled'], [$items['inbound.late']['severity'], $items['inbound.late']['title'], $items['inbound.late']['url']]);
        $this->assertSame(['warning', 'Un camion așteaptă la poartă de 40 min'], [$items['inbound.gate']['severity'], $items['inbound.gate']['title']]);
        $this->assertArrayNotHasKey('inbound.issues', $items);

        $list = $this->get($this->url('inbound'))->getContent();
        $this->assertStringContainsString('Întârzie 30 min', $list);
        $this->assertStringContainsString('La poartă de 40 min', $list);
        $this->assertStringContainsString('class="dock-now"', $this->get($this->url('inbound/docks'))->assertOk()->getContent());
    }

    public function testSearchFindsArrivalsByNumberSupplierAndPlate(): void
    {
        $id = $this->announce('AVZ-7781', '16:00', dock: 2);
        $this->api('POST', "api/arrivals/{$id}/check-in", ['plate' => 'B 214 MKD'])->assertOk();

        foreach (['avz-7781', 'textil prod', 'b214mkd'] as $query) {
            $group = collect($this->api('GET', 'api/search?q=' . urlencode($query))->json('groups'))->firstWhere('title', 'Sosiri');
            $this->assertSame('AVZ-7781', $group['hits'][0]['title'] ?? null, $query);
        }
        $this->assertSame('inbound?date=2026-11-18&q=AVZ-7781', $group['hits'][0]['url']);
        $this->assertStringContainsString('AVZ-7781', $this->get($this->url($group['hits'][0]['url']))->getContent());
    }

    private function announce(string $number, string $time, int $dock): int
    {
        return (int) $this->tenant->run(static fn () => app(ArrivalRepository::class)->save(Arrival::announce(
            $number, 'Textil Prod SRL', '18216962', new DateTimeImmutable("2026-11-18 {$time}:00"), 60, $dock, null,
            [new ArrivalLine('SKU-1', 'Tricouri din bumbac', 'BUC', 96), new ArrivalLine('SKU-2', 'Prosoape din bumbac', 'BUC', 30)],
            new DateTimeImmutable('2026-11-17 15:00:00'),
        ))->id);
    }

    private function at(string $time): void
    {
        $this->app->instance(Clock::class, new FixedClock(new DateTimeImmutable("2026-11-18 {$time}:00")));
    }
}
