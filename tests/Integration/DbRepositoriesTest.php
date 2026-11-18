<?php

use Illuminate\Support\Facades\DB;
use Tests\Support\TmsFixture;
use Tests\TenantTestCase;
use Tms\Labels\CorrectedFields;
use Tms\Labels\LabelOverrideRepository;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlanRepository;
use Tms\Planning\PlanService;
use Tms\Transport\Method;

/**
 * Repository-urile pe PostgreSQL: dau obiecte, scriu rândurile cum le așteaptă
 * tabelele, iar ce nu se mai poate citi (rânduri vechi sau stricate) lasă deoparte.
 *
 * @internal
 */
final class DbRepositoriesTest extends TenantTestCase
{
    use TmsFixture;

    public function testMovesComeBackAsTargetsAndUnreadableOnesAreSkipped(): void
    {
        $plans = app(PlanRepository::class);
        $plans->saveMove('CMD-1', MoveTarget::vehicle('v2'), new DateTimeImmutable('2026-11-18 16:30:00'));
        DB::table('order_moves')->insert(['order_number' => 'CMD-2', 'target' => 'drum-vechi', 'moved_at' => '2026-11-18 16:31:00']);

        $moves = $plans->moves();

        $this->assertSame(['CMD-1'], array_keys($moves));
        $this->assertSame([Method::Flota, 'v2'], [$moves['CMD-1']->method, $moves['CMD-1']->vehicleId]);
        $this->assertSame(['vehicle:v2', '2026-11-18 16:30:00'], array_values((array) DB::table('order_moves')->where('order_number', 'CMD-1')->first(['target', 'moved_at'])));
    }

    public function testConfirmedDayIsReadBackAsTransports(): void
    {
        $this->loadFixture();
        $day   = app(PlanService::class)->plan();
        $plans = app(PlanRepository::class);
        $first = $day->plan->orders[0];

        $plans->saveSnapshot($day->date, new DateTimeImmutable('2026-11-18 18:40:00'), $day->plan->orders);
        DB::table('plan_items')->insert(['plan_date' => '2026-11-10', 'order_number' => 'CMD-VECHE', 'method' => 'metoda-veche', 'reason' => '—']);

        $this->assertSame('2026-11-18 18:40:00', $plans->confirmedAt($day->date)->format('Y-m-d H:i:s'));
        $this->assertNull($plans->confirmedAt('2026-11-17'));

        $found = $plans->confirmedTransport([$first->order->number, 'CMD-VECHE']);
        $this->assertSame([$first->order->number], array_keys($found)); // metoda veche nu se mai poate citi
        $this->assertSame([$first->method, $first->reason], [$found[$first->order->number]->method, $found[$first->order->number]->reason]);

        $this->assertSame($day->plan->numbers(Method::Curier), $plans->confirmedNumbersWithMethod(Method::Curier));
        $this->assertSame(count($day->plan->orders), DB::table('plan_items')->where('plan_date', $day->date)->count());
    }

    public function testCorrectionsKeepOnlyFieldsThatStillExist(): void
    {
        $overrides = app(LabelOverrideRepository::class);
        $overrides->insert('CMD-1', CorrectedFields::of(['recipient.name' => 'Ana Pop', 'camp-necunoscut' => 'x']), new DateTimeImmutable('2026-11-18 10:00:00'));
        DB::table('label_overrides')->insert(['key' => 'CMD-2', 'fields' => '{"notes":"Fragil","camp-vechi":"x"}', 'updated_at' => '2026-11-01 10:00:00']);

        $found = $overrides->find(['CMD-1', 'CMD-2', 'CMD-3']);

        $this->assertSame(['CMD-1', 'CMD-2'], array_keys($found));
        $this->assertSame(['recipient.name' => 'Ana Pop'], $found['CMD-1']->values);
        $this->assertSame(['notes' => 'Fragil'], $found['CMD-2']->values);
        $this->assertSame('{"recipient.name":"Ana Pop"}', DB::table('label_overrides')->where('key', 'CMD-1')->value('fields'));
    }
}
