<?php

use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\TestData;
use Tests\TestCase;
use Tms\ETransport\ETransport;
use Tms\ETransport\InvalidDeclaration;
use Tms\ETransport\NothingToDeclare;
use Tms\ETransport\OrderNotOnTrip;
use Tms\ETransport\TripDeclarations;
use Tms\ETransport\TripNotFound;
use Tms\Planning\PlannedOrder;
use Tms\Planning\Trip;
use Tms\Settings\Settings;

/**
 * Declarațiile e-Transport pentru cursa unei dube, pe planul zilei de test
 * (18.11.2026, transport pe 19.11).
 *
 * @internal
 */
final class TripDeclarationsTest extends TestCase
{
    use InMemoryTms;

    private const DAY = '2026-11-19';

    public function testSummaryHasEveryStopInOrder(): void
    {
        [$declarations, $trip] = $this->declarations();
        $summary               = $declarations->summary('v1', self::DAY);
        $stops                 = array_column($summary['consignments'], 'stop');

        $this->assertSame(range(1, count($trip->stops)), $stops);
        $this->assertSame(array_map(static fn (PlannedOrder $s) => $s->order->number, $trip->stops), array_column($summary['consignments'], 'id'));
        $this->assertSame([[], false], [$summary['missingCompany'], $summary['planConfirmed']]);
        $this->assertSame(['B01TMS', self::DAY], [$summary['vehicle']['plateCode'], $summary['date']]);
        $this->assertNotContains(false, array_column($summary['consignments'], 'valid')); // firma are toate datele
    }

    public function testOneDeclarationPerStopWithItsFileName(): void
    {
        [$declarations, $trip] = $this->declarations();
        $stop                  = $trip->stops[1];

        $file = $declarations->declaration('v1', $stop->order->number, self::DAY);

        $this->assertSame("eTransport_2026-11-19_B01TMS_2_{$stop->order->number}.xml", $file['name']);
        $this->assertSame([], ETransport::validate($file['xml']));
    }

    public function testOrderThatIsNotOnTheTripIsRefused(): void
    {
        [$declarations] = $this->declarations();

        $this->expectException(OrderNotOnTrip::class);
        $this->expectExceptionMessage('Comanda CMD-99999 nu e pe cursa B 01 TMS.');
        $declarations->declaration('v1', 'CMD-99999', self::DAY);
    }

    public function testVanWithoutATripIsRefused(): void
    {
        [$declarations] = $this->declarations();

        $this->expectException(TripNotFound::class);
        $declarations->summary('v9', self::DAY);
    }

    public function testMissingCompanyDataIsExplainedNotDumpedAsSchemaErrors(): void
    {
        [$declarations, $trip] = $this->declarations(withCompany: false);

        $this->expectException(InvalidDeclaration::class);
        $this->expectExceptionMessage('Completează în Setări: denumirea firmei, CUI-ul firmei, strada depozitului.');
        $declarations->declaration('v1', $trip->stops[0]->order->number, self::DAY);
    }

    public function testArchiveCanKeepOnlyTheConsignmentsOverTheLimit(): void
    {
        // pe cursa v3, o singură partidă din 9 trece de prag
        [$declarations, $trip] = $this->declarations('v3');
        $required              = array_values(array_filter($trip->stops, static fn (PlannedOrder $s) => ETransport::isRequired($s->order)));
        $this->assertCount(1, $required);
        $this->assertGreaterThan(1, count($trip->stops));

        $all  = $declarations->archive('v3', self::DAY, onlyRequired: false);
        $only = $declarations->archive('v3', self::DAY, onlyRequired: true);

        $this->assertCount(count($trip->stops), $all['files']);
        $this->assertSame(["eTransport_2026-11-19_B03TMS_{$required[0]->stop}_{$required[0]->order->number}.xml"], array_keys($only['files']));
        $this->assertSame(['eTransport_2026-11-19_B03TMS.zip', 'eTransport_2026-11-19_B03TMS_obligatorii.zip'], [$all['name'], $only['name']]);
    }

    public function testArchiveWithNothingOverTheLimitIsRefused(): void
    {
        [$declarations] = $this->declarations(); // pe cursa v1 nicio partidă nu trece de prag

        $this->expectException(NothingToDeclare::class);
        $declarations->archive('v1', self::DAY, onlyRequired: true);
    }

    /** @return array{0: TripDeclarations, 1: Trip} */
    private function declarations(string $vehicle = 'v1', bool $withCompany = true): array
    {
        $planning = $this->memService();
        if ($withCompany) {
            $planning->saveSettings(Settings::defaults()->withCompany(TestData::company()));
        }

        return [new TripDeclarations($planning), $planning->plan()->plan->trip($vehicle)];
    }
}
