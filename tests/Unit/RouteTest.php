<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\BuildsOrders;
use Tms\Fleet\Vehicle;
use Tms\Orders\Package;
use Tms\Planning\Insertion;
use Tms\Planning\Route;
use Tms\Routing\DistanceMatrix;

/**
 * Cursa unei mașini: volumul care încape, unde intră o comandă și ordinea opririlor.
 *
 * @internal
 */
final class RouteTest extends TestCase
{
    use BuildsOrders;

    public function testEmptyRouteMeansThereAndBack(): void
    {
        $brasov = self::order('A', 'Brașov');
        $at     = $this->route()->insertion($brasov);

        $this->assertSame(0, $at->position);
        $this->assertEqualsWithDelta(2 * DistanceMatrix::estimateKm(self::depot(), $brasov->point), $at->extraKm, 1e-9);
    }

    public function testInsertionAddsExactlyTheKmItPromised(): void
    {
        $route = $this->route();
        foreach (['Brașov', 'Constanța'] as $city) {
            $stop = self::assignment(self::order($city, $city));
            $route->insert($stop, $route->insertion($stop->order));
        }

        $ploiesti = self::assignment(self::order('C', 'Ploiești')); // pe drumul spre Brașov
        $before   = $route->km();
        $at       = $route->insertion($ploiesti->order);
        $route->insert($ploiesti, $at);

        $this->assertLessThan(5, $at->extraKm);
        $this->assertEqualsWithDelta($before + $at->extraKm, $route->km(), 1e-6);
        $this->assertSame('v1', $ploiesti->result()->vehicleId);
    }

    public function testOnlyEightyFivePercentOfTheVolumeIsUsable(): void
    {
        $route = new Route(new Vehicle('v1', 'B 01 TST', 'Dubă', 100, 100, 100), self::depot(), new DistanceMatrix()); // 1 m³

        $this->assertTrue($route->fits(self::order('A', 'Brașov', package: new Package(100, 100, 85, 10))));
        $this->assertFalse($route->fits(self::order('B', 'Brașov', package: new Package(100, 100, 86, 10))));
    }

    public function testOptimizeRemovesCrossings(): void
    {
        $route = $this->route();
        // nord, sud, vest, est, în ordinea asta: drumul se încrucișează
        foreach (['Ploiești', 'Giurgiu', 'Pitești', 'Constanța'] as $i => $city) {
            $route->insert(self::assignment(self::order($city, $city)), new Insertion(0.0, $i));
        }
        $before = $route->km();

        $route->optimize();

        $this->assertLessThan($before, $route->km());
        $this->assertCount(4, $route->stops());
    }

    private function route(): Route
    {
        return new Route(new Vehicle('v1', 'B 01 TST', 'Dubă', 430, 175, 190), self::depot(), new DistanceMatrix());
    }
}
