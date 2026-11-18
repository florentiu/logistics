<?php

use CodeIgniter\Test\CIUnitTestCase;
use Tests\Support\Golden;
use Tests\Support\InMemory\InMemoryTms;

/**
 * Nucleul fără bază de date și fără framework: aceleași rezultate ca prin
 * baza de date (aceeași referință ca testul de caracterizare).
 *
 * @internal
 */
final class PlanServiceTest extends CIUnitTestCase
{
    use Golden;
    use InMemoryTms;

    public function testSamePlanAsThroughTheDatabase(): void
    {
        $service = $this->memService();
        $this->moveLikeFixture($service);

        $this->assertGolden('plan-cu-mutari', $service->plan());
    }

    public function testConfirmUsesTheClock(): void
    {
        $service = $this->memService();
        $plan    = $service->plan();
        $open    = array_column(array_filter($plan['orders'], static fn ($o) => $o['method'] === 'neplanificat'), 'id');
        $this->assertNotEmpty($open);

        try {
            $service->confirm();
            $this->fail('Planul cu comenzi neplanificate nu trebuie confirmat.');
        } catch (DomainException $e) {
            $this->assertStringStartsWith('Mai ai ' . count($open), $e->getMessage());
        }

        $service->move($open, 'curier');
        $confirmed = $service->confirm();

        $this->assertSame(self::NOW, (new DateTimeImmutable($confirmed['confirmedAt']))->format('Y-m-d H:i:s'));
        $this->assertSame(['method' => 'curier', 'reason' => 'Mutată manual'], $service->transportFor([$open[0]])[$open[0]]);

        // o mutare nouă face planul din nou neconfirmat
        $service->move([$open[0]], null);
        $this->assertNull($service->plan()['confirmedAt']);
    }
}
