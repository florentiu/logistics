<?php

use App\Infrastructure\DbOrderRepository;
use App\Models\OrderModel;
use CodeIgniter\Test\CIUnitTestCase;
use CodeIgniter\Test\DatabaseTestTrait;
use Config\Services;
use Tests\Support\Golden;
use Tests\Support\TmsFixture;
use Tms\Routing\Geometry;

/**
 * Căutarea comenzilor și rutarea (cache-ul de distanțe/drumuri), fotografiate
 * înainte de refactorizare. Serverul de rutare nu e pornit în teste.
 *
 * @internal
 */
final class OrdersAndRoutingCharacterizationTest extends CIUnitTestCase
{
    use DatabaseTestTrait;
    use Golden;
    use TmsFixture;

    protected function setUp(): void
    {
        parent::setUp();
        $this->loadFixture();
    }

    public function testOrderSearch(): void
    {
        $numbers = static fn (OrderModel $m): array => array_column($m->orderBy('id')->findAll(), 'number');
        $first   = (new OrderModel())->orderBy('id')->first();

        $this->assertGolden('cautare-comenzi', [
            'day'        => $numbers((new OrderModel())->filter('2026-11-18', null, null)),
            'search'     => $numbers((new OrderModel())->filter(null, 'Bra', null)),
            'zone'       => $numbers((new OrderModel())->filter('2026-11-17', null, 'banat')),
            'all'        => $numbers((new OrderModel())->filter('2026-11-16', 'SRL', 'muntenia')),
            'nextNumber' => (new DbOrderRepository($this->db))->nextNumber(),
            'present'    => OrderModel::present($first),
        ]);
    }

    public function testRoutingUsesCacheAndFailsSoftly(): void
    {
        $a = ['lat' => 44.4268, 'lng' => 26.1025];
        $b = ['lat' => 45.6427, 'lng' => 25.5887];
        $c = ['lat' => 44.9419, 'lng' => 26.0225];
        $keys = array_map(Geometry::key(...), [$a, $b, $c]);

        $rows = [];
        foreach ($keys as $i => $from) {
            foreach ($keys as $j => $to) {
                if ($i !== $j) {
                    $rows[] = ['from_key' => $from, 'to_key' => $to, 'km' => 100 + $i * 10 + $j, 'minutes' => 60 + $i + $j];
                }
            }
        }
        $this->db->table('road_distances')->insertBatch($rows);

        $routing = Services::roads($this->db);
        $coords  = sprintf('%.5f,%.5f;%.5f,%.5f', $a['lng'], $a['lat'], $b['lng'], $b['lat']);
        $this->db->table('road_routes')->insert(['route_key' => sha1($coords), 'km' => 171.5, 'minutes' => 160, 'geometry' => json_encode([[44.4268, 26.1025], [45.6427, 25.5887]]), 'created_at' => '2026-11-18 10:00:00']);

        $this->assertGolden('rutare', [
            'keys'          => $keys,
            'cachedMatrix'  => $routing->matrix([$a, $b, $c]),
            'onePoint'      => $routing->matrix([$a, $a]),
            'missingMatrix' => $routing->matrix([$a, ['lat' => 46.77, 'lng' => 23.62]]),
            'cachedRoute'   => $routing->route([$a, $b]),
            'missingRoute'  => $routing->route([$a, $c]),
            'simplify'      => Geometry::simplify([[44.0, 26.0], [44.00001, 26.5], [44.0, 27.0], [44.5, 27.5], [44.0, 26.0]]),
        ]);
    }
}
