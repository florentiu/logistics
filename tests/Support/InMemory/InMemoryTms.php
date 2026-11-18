<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tests\Support\TestData;
use Tms\Labels\LabelCorrections;
use Tms\Labels\LabelFactory;
use Tms\Labels\ParcelLabels;
use Tms\Labels\ParcelList;
use Tms\Labels\QrSvg;
use Tms\Planning\MoveTarget;
use Tms\Planning\PlanService;
use Tms\Planning\TransportLookup;
use Tms\Routing\EstimatedRoads;
use Tms\Settings\SettingsStore;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;
use Tms\Shared\UrlGenerator;

/**
 * Nucleul construit doar cu implementări în memorie (fără bază de date și fără
 * framework), pe aceleași date fixe ca TmsFixture (TestData), la 18.11.2026, 17:00.
 */
trait InMemoryTms
{
    private const NOW = TestData::NOW;

    private ?InMemoryOrders $memOrders = null;
    private ?InMemoryPlans $memPlans   = null;
    private ?InMemoryLabelOverrides $memOverrides = null;

    /** @param ?Clock $clock implicit oprit la 18.11.2026, 17:00 */
    private function memService(?Clock $clock = null): PlanService
    {
        $this->memOrders ??= new InMemoryOrders(TestData::orders());
        $this->memPlans  ??= new InMemoryPlans();
        $clock           ??= new FixedClock(new DateTimeImmutable(self::NOW));

        return new PlanService(
            $this->memOrders,
            new InMemoryFleet(TestData::fleet()),
            new SettingsStore(new InMemorySettings(), $clock),
            $this->memPlans,
            new EstimatedRoads(),
            $clock,
        );
    }

    private function memLabels(PlanService $planning): ParcelLabels
    {
        return new ParcelLabels(
            $planning,
            $this->memOrders,
            new LabelFactory(self::urls(), new QrSvg()),
            $this->memCorrections(),
            new TransportLookup($this->memPlans),
        );
    }

    /** Lista coletelor, cu aceleași corecturi ca foile din memLabels(). */
    private function memParcelList(PlanService $planning): ParcelList
    {
        return new ParcelList($planning, $this->memCorrections());
    }

    private function memCorrections(): LabelCorrections
    {
        $this->memOverrides ??= new InMemoryLabelOverrides();

        return new LabelCorrections($this->memOverrides, new FixedClock(new DateTimeImmutable(self::NOW)));
    }

    private static function urls(): UrlGenerator
    {
        return new class () implements UrlGenerator {
            public function to(string $path): string
            {
                return 'http://example.com/' . $path;
            }
        };
    }

    /** Aceleași mutări ca TmsFixture::loadMoves. */
    private function moveLikeFixture(PlanService $service): void
    {
        $window = array_values(array_filter(
            TestData::orders(),
            static fn ($o) => $o['received_at'] >= '2026-11-17 16:00:00' && $o['received_at'] < '2026-11-18 16:00:00',
        ));
        usort($window, static fn ($a, $b) => $a['received_at'] <=> $b['received_at']);
        $numbers = array_column($window, 'number');

        foreach ([0 => 'platforma', 5 => 'vehicle:v2', 10 => 'neplanificat', 15 => 'flota'] as $i => $target) {
            $service->move([$numbers[$i]], MoveTarget::parse($target));
        }
    }
}
