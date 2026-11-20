<?php

use PHPUnit\Framework\TestCase;
use Tms\Orders\Order;
use Tms\Planning\MoveTarget;
use Tms\Transport\Method;

/**
 * Comanda, coletele ei și destinațiile unei mutări.
 *
 * @internal
 */
final class OrderTest extends TestCase
{
    public function testTotalsComeFromThePackages(): void
    {
        $order = Order::fromRow(self::row(packages: '[{"l":60,"w":40,"h":40,"kg":7},{"l":120,"w":80,"h":150,"kg":200}]'));

        $this->assertSame(2, $order->parcels);
        $this->assertSame(207.0, $order->kg);
        $this->assertSame(1.536, $order->m3);
        $this->assertTrue($order->hasPallet);
        $this->assertSame([], $order->lines);
        $this->assertSame(45.6427, $order->point->lat);
    }

    public function testReceivedLabelSaysTodayYesterdayOrTheDay(): void
    {
        $now   = new DateTimeImmutable('2026-11-18 17:00:00');
        $label = static fn (string $at) => Order::fromRow(self::row(receivedAt: $at))->receivedLabel($now);

        $this->assertSame('14:05', $label('2026-11-18 14:05:00'));
        $this->assertSame('ieri 14:05', $label('2026-11-17 14:05:00'));
        $this->assertSame('16.11 14:05', $label('2026-11-16 14:05:00'));
    }

    public function testMoveTargetIsAMethodOrAVan(): void
    {
        $van     = MoveTarget::parse('vehicle:v1');
        $courier = MoveTarget::parse('curier');

        $this->assertSame([Method::Flota, 'v1', 'vehicle:v1'], [$van->method, $van->vehicleId, (string) $van]);
        $this->assertSame([Method::Curierat, null, 'curier', 'curier'], [$courier->method, $courier->vehicleId, $courier->carrierId, (string) $courier]);
        foreach (['', 'vehicle:', 'curierat', 'Nume Cu Spații'] as $value) {
            $this->assertNull(MoveTarget::parse($value), $value);
        }
    }

    private static function row(string $receivedAt = '2026-11-18 14:05:00', string $packages = '[{"l":60,"w":40,"h":40,"kg":7}]'): array
    {
        return [
            'number'      => 'CMD-1',
            'received_at' => $receivedAt,
            'client'      => 'Client SRL',
            'city'        => 'Brașov',
            'county'      => 'BV',
            'zone'        => 'transilvania',
            'lat'         => '45.6427',
            'lng'         => '25.5887',
            'packages'    => $packages,
            'lines'       => null,
        ];
    }
}
