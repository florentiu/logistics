<?php

use Illuminate\Support\Facades\DB;
use Tests\TenantFeatureTestCase;
use Tms\Planning\PlanRepository;

/**
 * Datele sintetice (php artisan tms:date-sintetice) pe firma de test, care are deja
 * comenzile fixe până la 18.11, 17:00: completează după ele, prin serviciile
 * aplicației (planuri confirmate, AWB, stări), nu dublează nimic la o rulare nouă și
 * nu rulează în producție.
 *
 * @internal
 */
final class SyntheticDataTest extends TenantFeatureTestCase
{
    private const UNTIL = '2026-11-20 12:00';

    public function testItFillsTheCompanyUpToTheGivenTimeThroughTheApp(): void
    {
        $before = $this->tenant->run(static fn () => [DB::table('orders')->count(), DB::table('orders')->max('number'), DB::table('orders')->max('received_at')]);

        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])
            ->expectsOutputToContain('Comenzi:')
            ->expectsOutputToContain('Planificare: confirmat')
            ->expectsOutputToContain('Expedieri:')
            ->expectsOutputToContain('Sosiri:')
            ->expectsOutputToContain('Depozit:')
            ->expectsOutputToContain('Încărcare:')
            ->assertSuccessful();

        $this->tenant->run(function () use ($before) {
            $new = DB::table('orders')->where('received_at', '>', $before[2])->orderBy('received_at')->get();
            $this->assertCount(DB::table('orders')->count() - $before[0], $new, 'doar după ultima comandă existentă');
            $this->assertSame('CMD-' . ((int) substr((string) $before[1], 4) + 1), $new->first()->number); // numerele continuă
            $this->assertLessThanOrEqual(self::UNTIL . ':00', $new->last()->received_at);
            $this->assertSame(count(json_decode($new->first()->packages, true)), (int) $new->first()->parcels);
            $this->assertNotEmpty(json_decode($new->first()->lines, true));

            // zilele trecute: planul confirmat de dispecer; azi, încă nu (se confirmă seara)
            $plans = app(PlanRepository::class);
            $this->assertNotNull($plans->confirmedAt('2026-11-19'));
            $this->assertNull($plans->confirmedAt('2026-11-20'));

            // expedierile din planuri: AWB scris de dispecer, stările de la transportator
            $this->assertGreaterThan(0, DB::table('shipments')->whereNotNull('awb')->count());
            $this->assertGreaterThan(0, DB::table('shipments')->where('status', 'delivered')->count());
            $this->assertTrue(DB::table('history')->where('action', 'plan.confirmed')->where('user_name', 'Ana Test')->exists());
            $this->assertTrue(DB::table('history')->where('action', 'shipment.booked')->where('user_name', 'Ana Test')->exists());
            $this->assertFalse(DB::table('history')->where('action', 'shipment.status')->where('user_name', '!=', 'Sistem')->exists());

            // sosirile: avizele zilelor (mâine se anunță abia la 15:00), camioanele trecute prin recepție
            $this->assertTrue(DB::table('arrivals')->where('number', 'like', 'AVZ-261119%')->exists());
            $this->assertFalse(DB::table('arrivals')->where('number', 'like', 'AVZ-261121%')->exists());
            $this->assertGreaterThan(0, DB::table('arrivals')->where('status', 'departed')->count());
            $this->assertTrue(DB::table('history')->where('action', 'arrival.received')->where('user_name', 'Ana Test')->exists());
            $this->assertSame(0, DB::table('arrivals')->where('status', 'unloading')->where('expected_at', '<', '2026-11-20 00:00:00')->count(), 'zilele trecute: niciun camion rămas la rampă');

            // depozitul: rafturile, marfa intrată din recepții și pusă pe rafturi
            $this->assertSame(120, DB::table('locations')->where('rack_row', '!=', '')->count()); // 4 rânduri × 10 coloane × 3 niveluri
            $this->assertSame(2, DB::table('locations')->whereNotNull('blocked_reason')->count());
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'receipt')->exists());
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'putaway')->where('user_name', 'Ana Test')->exists());
            $this->assertSame(0, DB::table('stock')->where('location', 'RECEPTIE')->where('since', '<', '2026-11-19 12:00:00')->count(), 'ce s-a recepționat demult e pe rafturi');

            // marfa vine cu 5 zile înaintea comenzilor sintetice (13.11): depozitul nu pornește gol
            $this->assertTrue(DB::table('arrivals')->where('number', 'like', 'AVZ-261109%')->exists());
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'receipt')->where('at', '<', '2026-11-13 00:00:00')->exists());

            // culegerea: comenzile cu produse au liste; cele de ieri sunt culese și încărcate
            $this->assertTrue(DB::table('picks')->where('status', 'loaded')->exists());
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'pick')->where('user_name', 'Ana Test')->exists());
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'dispatch')->whereNull('to_location')->exists());
            $this->assertSame(0, DB::table('picks')->where('status', '!=', 'loaded')->where('created_at', '<', '2026-11-19 00:00:00')->count(), 'comenzile de alaltăieri au plecat');

            // încărcarea: planul de ieri a plecat azi dimineață, pe curse (mașinile, apoi curierul)
            $loads = DB::table('loads')->where('plan_date', '2026-11-19')->pluck('loaded_at', 'load_key');
            $this->assertTrue($loads->keys()->contains(static fn (string $key) => str_starts_with($key, 'flota:')));
            $this->assertSame([], $loads->reject(static fn (string $at) => $at >= '2026-11-20 06:30:00' && $at <= '2026-11-20 08:45:00')->all());
            $this->assertSame(0, DB::table('picks')->join('plan_items', 'plan_items.order_number', '=', 'picks.order_number')->where('plan_items.plan_date', '2026-11-19')->where('picks.status', '!=', 'loaded')->count(), 'tot planul de ieri e încărcat');
        });

        // rulată din nou până la aceeași oră: nimic nou
        $count = $this->tenant->run(static fn () => [DB::table('orders')->count(), DB::table('shipment_events')->count()]);
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])->expectsOutputToContain('deja la zi')->assertSuccessful();
        $this->assertSame($count, $this->tenant->run(static fn () => [DB::table('orders')->count(), DB::table('shipment_events')->count()]));

        // mai târziu: doar ce a trecut între timp
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => '2026-11-20 20:00'])->assertSuccessful();
        $this->tenant->run(function () {
            $this->assertNotNull(app(PlanRepository::class)->confirmedAt('2026-11-20'));
            $this->assertSame(0, DB::table('orders')->where('received_at', '>', '2026-11-20 20:00:00')->count());
        });
    }

    public function testAnAllSyntheticCompanyHasGoodsForItsOrdersFromTheFirstDay(): void
    {
        $this->tenant->run(static fn () => DB::table('orders')->delete()); // fără comenzile fixe ale testelor: totul sintetic, de la 13.11
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])->assertSuccessful();

        $this->tenant->run(function () {
            $first = (string) DB::table('orders')->min('received_at');
            $this->assertStringStartsWith('2026-11-13', $first);
            $this->assertTrue(DB::table('stock_moves')->where('kind', 'putaway')->where('at', '<', $first)->exists(), 'pe rafturi înainte de prima comandă');

            // avizele aduc din fiecare produs cât se vinde, plus rezerva: lipsurile sunt rare
            $picks = DB::table('picks')->count();
            $short = DB::table('picks')->whereExists(static fn ($q) => $q->from('pick_lines')->whereColumn('pick_lines.pick_id', 'picks.id')->whereNull('location'))->count();
            $this->assertGreaterThan(300, $picks);
            $this->assertLessThanOrEqual(0.05 * $picks, $short, "{$short} din {$picks} liste au lipsuri");
        });
    }

    public function testAModuleTurnedOnLaterGetsTheWholeHistory(): void
    {
        $this->modules(['--opreste' => ['inbound']]);
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])->assertSuccessful();
        $this->assertSame(0, $this->tenant->run(static fn () => DB::table('arrivals')->count()));

        $this->modules(['--porneste' => ['inbound']]);
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])
            ->expectsOutputToContain('Sosiri:')
            ->doesntExpectOutputToContain('Comenzi:') // celelalte module sunt deja la zi
            ->assertSuccessful();

        $this->tenant->run(function () {
            $this->assertTrue(DB::table('arrivals')->where('expected_at', '<', '2026-11-15 00:00:00')->exists(), 'de la începutul datelor sintetice');
            $this->assertSame(0, DB::table('arrivals')->where('status', 'scheduled')->where('expected_at', '<', '2026-11-19 00:00:00')->count(), 'zilele trecute: camioanele au venit sau avizele s-au anulat');
        });

        // rulată din nou: nimic de făcut, niciun pas dublat
        $events = $this->tenant->run(static fn () => DB::table('history')->count());
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => self::UNTIL])->expectsOutputToContain('deja la zi')->assertSuccessful();
        $this->assertSame($events, $this->tenant->run(static fn () => DB::table('history')->count()));
    }

    public function testItRefusesProductionUnknownCompaniesAndBadOptions(): void
    {
        $this->artisan('tms:date-sintetice', ['firma' => 'nu-exista'])->assertFailed();
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--zile' => '0'])->assertFailed();
        $this->artisan('tms:date-sintetice', ['firma' => 'test', '--pana-la' => 'ieri dimineață'])->assertFailed();

        $this->app['env'] = 'production';
        try {
            $this->artisan('tms:date-sintetice', ['firma' => 'test'])->expectsOutputToContain('producție')->assertFailed();
        } finally {
            $this->app['env'] = 'testing';
        }
        $this->assertSame(0, $this->tenant->run(static fn () => DB::table('orders')->where('received_at', '>', '2026-11-18 17:00:00')->count()));
    }

    /**
     * Schimbă modulele firmei de test; cererea următoare citește firma din nou (ca în CompanyModulesTest).
     *
     * @param array<string, mixed> $options
     */
    private function modules(array $options): void
    {
        $this->artisan('tms:module', ['firma' => 'test', ...$options])->assertSuccessful();
        tenancy()->end();
    }
}
