<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\BuildsOrders;
use Tms\Orders\Package;
use Tms\Settings\Settings;
use Tms\Transport\Method;

/**
 * Pragurile din Setări (cu valorile implicite).
 *
 * @internal
 */
final class PlanningRulesTest extends TestCase
{
    use BuildsOrders;

    public function testBigMeansManyBoxesLotsOfVolumeOrAPallet(): void
    {
        $rules = Settings::defaults()->rules; // de la 8 cutii sau de la 0,6 m³

        $this->assertFalse($rules->isBig(self::order('A', 'Brașov', boxes: 6)));                               // 0,576 m³
        $this->assertTrue($rules->isBig(self::order('B', 'Brașov', boxes: 8)));
        $this->assertTrue($rules->isBig(self::order('C', 'Brașov', package: new Package(100, 100, 60, 20))));   // 0,6 m³
        $this->assertTrue($rules->isBig(self::order('D', 'Brașov', package: new Package(120, 80, 30, 50))));    // palet
    }

    public function testSmallOrdersFollowTheZoneSetting(): void
    {
        $rules = Settings::defaults()->rules;

        $this->assertSame(Method::Curier, $rules->smallMethodFor('dobrogea'));
        $this->assertSame(Method::Platforma, $rules->smallMethodFor('transilvania'));
        $this->assertSame(Method::Platforma, $rules->smallMethodFor('zona-necunoscuta'));
    }

    public function testCouriersChargePerParcelAndTheFleetPerKm(): void
    {
        $rules = Settings::defaults()->rules;
        $order = self::order('A', 'Constanța', boxes: 3);

        $this->assertSame(54, $rules->parcelCost(Method::Platforma, $order));
        $this->assertSame(48, $rules->parcelCost(Method::Curier, $order));
        $this->assertNull($rules->parcelCost(Method::Flota, $order));
        $this->assertSame(48, $rules->courierCost($order)); // Dobrogea → curier
    }
}
