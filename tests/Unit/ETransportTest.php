<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\TestData;
use Tms\ETransport\ETransport;
use Tms\Fleet\Vehicle;
use Tms\Geo\Point;
use Tms\Orders\Order;
use Tms\Orders\Package;
use Tms\Settings\Company;
use Tms\Settings\Depot;

/**
 * Regulile RO e-Transport, câte una pe test: când se declară o partidă, ce lipsește,
 * și cum arată declarația (pe schema oficială ANAF).
 *
 * @internal
 */
final class ETransportTest extends TestCase
{
    public function testDeclarationIsRequiredOnlyAboveTheLimits(): void
    {
        $required = static fn (array ...$lines) => ETransport::isRequired(self::order($lines));

        $this->assertFalse($required(self::line(500, 10000)));            // exact pe prag: nu
        $this->assertTrue($required(self::line(500.01, 100)));            // peste 500 kg brut
        $this->assertTrue($required(self::line(10, 10000.01)));           // peste 10.000 lei fără TVA
        $this->assertTrue($required(self::line(300, 100), self::line(250, 100))); // se adună liniile partidei
    }

    public function testSummarySaysWhatTheConsignmentIsMissing(): void
    {
        $eTransport = new ETransport(TestData::company(), Depot::locate('București'));

        $empty = $eTransport->summary(self::order([], cui: null, street: null), stop: 2);
        $this->assertSame(['liniile de marfă', 'CUI-ul clientului', 'strada de livrare'], $empty['missing']);
        $this->assertSame([2, 0, 0.0, false], [$empty['stop'], $empty['lines'], $empty['grossKg'], $empty['required']]);

        $full = $eTransport->summary(self::order([self::line(600.456, 12000)]));
        $this->assertSame([], $full['missing']);
        $this->assertSame('Str. Gării 12, Brașov, BV', $full['address']);
        $this->assertSame([600.46, 12000.0, true], [$full['grossKg'], $full['valueLei'], $full['required']]);
    }

    public function testCompanyNeedsNameCuiAndStreetToDeclare(): void
    {
        $missing = static fn (Company $company) => (new ETransport($company, Depot::locate('București')))->missingCompanyData();

        $this->assertSame(['denumirea firmei', 'CUI-ul firmei', 'strada depozitului'], $missing(new Company()));
        $this->assertSame(['CUI-ul firmei'], $missing(new Company(name: 'Firma', cui: 'RO123', street: 'Str. A')));
        $this->assertSame([], $missing(TestData::company()));
    }

    public function testPlateKeepsOnlyLettersAndDigits(): void
    {
        $this->assertSame(['B01TMS', 'B01TMS', 'CJ123ABC'], array_map(ETransport::plate(...), ['B 01 TMS', 'b-01-tms', 'CJ 123 ABC']));
    }

    public function testDeclarationFollowsTheAnafSchema(): void
    {
        $order = self::order([self::line(600, 12000), self::line(40, 900)]);
        $xml   = (new ETransport(TestData::company(), Depot::locate('București')))->xml($order, self::van(), '2026-11-19');
        $doc   = new DOMDocument();
        $doc->loadXML($xml);
        $x = new DOMXPath($doc);
        $x->registerNamespace('e', ETransport::NS);
        $attr = static fn (string $path) => $x->evaluate("string({$path})");

        $this->assertSame([], ETransport::validate($xml));
        $this->assertSame(['12345678', 'CMD-1'], [$attr('/e:eTransport/@codDeclarant'), $attr('/e:eTransport/@refDeclarant')]);
        $this->assertSame(2, $x->query('//e:bunuriTransportate')->length);              // o linie de marfă = un bun
        $this->assertSame('600.00', $attr('//e:bunuriTransportate[1]/@greutateBruta'));   // cu două zecimale
        $this->assertSame(['B01TST', '2026-11-19'], [$attr('//e:dateTransport/@nrVehicul'), $attr('//e:dateTransport/@dataTransport')]);
        $this->assertSame(['40', 'București'], [$attr('//e:locStartTraseuRutier/e:locatie/@codJudet'), $attr('//e:locStartTraseuRutier/e:locatie/@denumireLocalitate')]);
        $this->assertSame(['8', 'Brașov'], [$attr('//e:locFinalTraseuRutier/e:locatie/@codJudet'), $attr('//e:locFinalTraseuRutier/e:locatie/@denumireLocalitate')]);
        $this->assertSame(0, $x->query('//e:locFinalTraseuRutier/e:locatie/@codPostal')->length); // ce lipsește nu se trimite gol
    }

    public function testDeclarationWithoutCompanyDataFailsTheSchema(): void
    {
        $xml = (new ETransport(new Company(), Depot::locate('București')))->xml(self::order([self::line(600, 100)]), self::van(), '2026-11-19');

        $this->assertNotSame([], ETransport::validate($xml));
    }

    public function testFileNameHasTheDayTheVanTheStopAndTheOrder(): void
    {
        $this->assertSame('eTransport_2026-11-19_B01TST_3_CMD-1.xml', ETransport::fileName(self::order([]), 3, self::van(), '2026-11-19'));
    }

    /** @param list<array<string, mixed>> $lines */
    private static function order(array $lines, ?string $cui = '87654321', ?string $street = 'Str. Gării'): Order
    {
        return new Order(
            number: 'CMD-1',
            receivedAt: '2026-11-18 10:00:00',
            client: 'Client SRL',
            clientCui: $cui,
            street: $street,
            streetNo: $street !== null ? '12' : null,
            postalCode: null,
            city: 'Brașov',
            county: 'BV',
            zone: 'transilvania',
            point: new Point(45.6427, 25.5887),
            packages: [new Package(60, 40, 40, 7)],
            lines: $lines,
        );
    }

    private static function line(float $grossKg, float $valueLei): array
    {
        return ['cn' => '64041100', 'name' => 'Încălțăminte sport', 'qty' => 8, 'unit' => 'PR', 'netKg' => round($grossKg * 0.9, 2), 'grossKg' => $grossKg, 'valueLei' => $valueLei];
    }

    private static function van(): Vehicle
    {
        return new Vehicle('v1', 'B 01 TST', 'Dubă', 430, 175, 190);
    }
}
