<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tms\Demo\DemoData;
use Tms\Labels\ParcelLabels;
use Tms\Planning\PlanService;
use Tms\Routing\EstimatedRoads;
use Tms\Shared\FixedClock;
use Tms\Shared\UrlGenerator;

/**
 * Nucleul construit doar cu implementări în memorie (fără bază de date și fără
 * CodeIgniter), pe aceleași date fixe ca TmsFixture: comenzile demo până la
 * 18.11.2026, 17:00.
 */
trait InMemoryTms
{
    private const NOW = '2026-11-18 17:00:00';

    private ?InMemoryOrders $memOrders = null;
    private ?InMemoryPlans $memPlans   = null;

    private function memService(): PlanService
    {
        $this->memOrders ??= new InMemoryOrders(DemoData::orders(7, new DateTimeImmutable(self::NOW)));
        $this->memPlans  ??= new InMemoryPlans();

        return new PlanService(
            $this->memOrders,
            new InMemoryFleet(DemoData::FLEET),
            new InMemorySettings(),
            $this->memPlans,
            new EstimatedRoads(),
            new FixedClock(new DateTimeImmutable(self::NOW)),
        );
    }

    private function memLabels(PlanService $planning): ParcelLabels
    {
        $urls = new class () implements UrlGenerator {
            public function to(string $path): string
            {
                return 'http://example.com/' . $path;
            }
        };

        return new ParcelLabels($planning, $this->memOrders, new InMemoryLabelOverrides(), $urls, new FixedClock(new DateTimeImmutable(self::NOW)));
    }

    /** Aceleași mutări ca TmsFixture::loadMoves. */
    private function moveLikeFixture(PlanService $service): void
    {
        $window = array_values(array_filter(
            DemoData::orders(7, new DateTimeImmutable(self::NOW)),
            static fn ($o) => $o['received_at'] >= '2026-11-17 16:00:00' && $o['received_at'] < '2026-11-18 16:00:00',
        ));
        usort($window, static fn ($a, $b) => $a['received_at'] <=> $b['received_at']);
        $numbers = array_column($window, 'number');

        foreach ([0 => 'platforma', 5 => 'vehicle:v2', 10 => 'neplanificat', 15 => 'flota'] as $i => $target) {
            $service->move([$numbers[$i]], $target);
        }
    }
}
