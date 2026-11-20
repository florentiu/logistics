<?php

namespace Tests\Support\InMemory;

use DateTimeImmutable;
use Tests\Support\FixedUser;
use Tests\Support\TestData;
use Tms\History\History;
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
use Tms\Shared\Actor;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;
use Tms\Shared\UrlGenerator;
use Tms\Shipping\Gateway\Gateways;
use Tms\Shipping\ShippingService;

/**
 * Nucleul construit doar cu implementări în memorie (fără bază de date și fără
 * framework), pe aceleași date fixe ca TmsFixture (TestData), la 18.11.2026, 17:00.
 * Acțiunile le face mereu același dispecer (memUser), iar istoricul e în memHistory.
 */
trait InMemoryTms
{
    private const NOW = TestData::NOW;

    private ?InMemoryOrders $memOrders = null;
    private ?InMemoryPlans $memPlans   = null;
    private ?InMemoryLabelOverrides $memOverrides = null;
    private ?InMemoryHistory $memHistory = null;
    private ?InMemoryShipments $memShipments = null;
    private ?InMemorySettings $memSettings = null;
    private ?Gateways $memGateways = null; // integrările transportatorilor (implicit niciuna: AWB de mână)

    /** @param ?Clock $clock implicit oprit la 18.11.2026, 17:00 */
    private function memService(?Clock $clock = null): PlanService
    {
        $this->memOrders ??= new InMemoryOrders(TestData::orders());
        $this->memPlans  ??= new InMemoryPlans();
        $clock           ??= new FixedClock(new DateTimeImmutable(self::NOW));

        return new PlanService(
            $this->memOrders,
            new InMemoryFleet(TestData::fleet()),
            new SettingsStore($this->memSettings ??= new InMemorySettings(), $clock),
            $this->memPlans,
            new EstimatedRoads(),
            $clock,
            $this->memHistoryOn($clock),
            [$this->memShipping($clock)], // la confirmare: expedierile (ca modulul Expedieri)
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
            $this->memHistoryOn(new FixedClock(new DateTimeImmutable(self::NOW))),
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

    /** Expedierile, în memShipments (aceleași pentru toată durata testului). */
    private function memShipping(Clock $clock): ShippingService
    {
        $this->memShipments ??= new InMemoryShipments();

        $this->memOrders   ??= new InMemoryOrders(TestData::orders());
        $this->memSettings ??= new InMemorySettings();

        return new ShippingService($this->memShipments, $this->memHistoryOn($clock), $clock, $this->memGateways ?? new Gateways(), $this->memOrders, new SettingsStore($this->memSettings, $clock));
    }

    /** Istoricul, comun pentru plan și foi, scris de memUser() după ceasul dat. */
    private function memHistoryOn(Clock $clock): History
    {
        $this->memHistory ??= new InMemoryHistory();

        return new History($this->memHistory, $clock, new FixedUser(self::memUser()));
    }

    private static function memUser(): Actor
    {
        return new Actor(7, 'Ana Test');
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
