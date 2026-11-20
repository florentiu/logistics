<?php

use PHPUnit\Framework\TestCase;
use Tests\Support\BuildsOrders;
use Tests\Support\TestData;
use Tms\Fleet\Vehicle;
use Tms\Geo\Point;
use Tms\Labels\Content;
use Tms\Labels\LabelFactory;
use Tms\Labels\LabelTransport;
use Tms\Labels\QrSvg;
use Tms\Labels\Recipient;
use Tms\Labels\Sender;
use Tms\Orders\Order;
use Tms\Orders\Package;
use Tms\Planning\Trip;
use Tms\Settings\Company;
use Tms\Settings\Depot;
use Tms\Shared\UrlGenerator;
use Tms\Transport\Carrier;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

/**
 * Blocurile foii de colet, fiecare cu regula lui: de unde vin datele și ce se
 * scrie (sau nu) pe foaie.
 *
 * @internal
 */
final class LabelBlocksTest extends TestCase
{
    use BuildsOrders;

    public function testRecipientComesFromTheOrderWithTheCountySpelledOut(): void
    {
        $full = Recipient::of(self::orderTo(street: 'Str. Gării', number: '12', cui: '87654321', postal: '500001'));
        $bare = Recipient::of(self::orderTo(street: null, number: null, cui: null, postal: null));

        $this->assertSame(['Str. Gării 12', 'Brașov', 'Brașov', '87654321', '500001'], [$full->street, $full->city, $full->county, $full->cui, $full->postal]);
        $this->assertSame(['', null, null], [$bare->street, $bare->cui, $bare->postal]); // fără spații rămase, fără „null”
    }

    public function testSenderIsTheCompanyLeavingFromTheDepot(): void
    {
        $full = Sender::of(TestData::company(), Depot::locate('Cluj-Napoca'));
        $bare = Sender::of(new Company(name: 'Firma'), Depot::locate('București'));

        $this->assertSame(['Firma Test SRL', '12345678', 'Str. Depozitului 7', 'Cluj-Napoca', 'Cluj'], [$full->name, $full->cui, $full->street, $full->city, $full->county]);
        $this->assertSame([null, ''], [$bare->cui, $bare->street]); // CUI gol nu apare pe foaie
    }

    public function testContentHasTheBoxButNotYetTheProduct(): void
    {
        $content = Content::of(new Package(60, 40, 35, 9));

        $this->assertSame(['', '', '', '60 × 40 × 35 cm', 9], [$content->name, $content->qty, $content->unit, $content->dims, $content->kg]);
    }

    public function testUitIsAskedOnlyOnTheFleetAndOverTheLimit(): void
    {
        $heavy = self::orderTo(grossKg: 600);
        $light = self::orderTo(grossKg: 40);
        $fleet = new LabelTransport(OrderTransport::by(Method::Flota, ''));

        $this->assertTrue($fleet->block($heavy)->uitRequired);
        $this->assertFalse($fleet->block($light)->uitRequired);
        $this->assertFalse((new LabelTransport(OrderTransport::byCarrier(new Carrier('curier', 'Curier', 16), '')))->block($heavy)->uitRequired); // curierul are AWB
    }

    public function testOnATripTheBlockHasTheVanAndTheStop(): void
    {
        $stops = [];
        foreach (['Ploiești', 'Brașov'] as $i => $city) {
            $assignment = self::assignment(self::order("S{$i}", $city));
            $assignment->stopAt($i + 1, '');
            $stops[] = $assignment->result();
        }
        $trip  = new Trip(new Vehicle('v1', 'B 01 TST', 'Dubă', 430, 175, 190), $stops, 'Brașov', 0.2, 14.3, 340, 300, 850, false, false);
        $block = LabelTransport::onTrip($trip, $stops[1])->block($stops[1]->order);

        $this->assertSame(['Mașina proprie', 'B 01 TST', 'Brașov', 2, 2], [$block->label, $block->plate, $block->destination, $block->stop, $block->stops]);
        $this->assertSame([true, false], [$block->isFleet(), $block->isCourier()]);
    }

    public function testFactoryMakesOneSheetPerParcelEachWithItsOwnCode(): void
    {
        $urls = new class () implements UrlGenerator {
            public function to(string $path): string
            {
                return "http://example.com/{$path}";
            }
        };
        $sheets = (new LabelFactory($urls, new QrSvg()))->forOrder(
            self::order('A', 'Brașov', boxes: 3),
            new LabelTransport(OrderTransport::byCarrier(new Carrier('curier', 'Curier', 16), '')),
            Sender::of(TestData::company(), Depot::locate('București')),
            '2026-11-19',
        );

        $this->assertSame(['A-01', 'A-02', 'A-03'], array_map(static fn ($s) => $s->code, $sheets));
        $this->assertSame([[1, 3], [2, 3], [3, 3]], array_map(static fn ($s) => [$s->n, $s->total], $sheets));
        $this->assertSame('http://example.com/labels/parcel/A/2', $sheets[1]->link);
        $this->assertCount(3, array_unique(array_map(static fn ($s) => $s->qr, $sheets))); // câte un cod QR pe colet
        $this->assertStringStartsWith('<svg', $sheets[0]->qr);
    }

    private static function orderTo(?string $street = 'Str. Gării', ?string $number = '12', ?string $cui = '87654321', ?string $postal = null, float $grossKg = 10): Order
    {
        return new Order(
            number: 'CMD-1',
            receivedAt: '2026-11-18 10:00:00',
            client: 'Client SRL',
            clientCui: $cui,
            street: $street,
            streetNo: $number,
            postalCode: $postal,
            city: 'Brașov',
            county: 'BV',
            zone: 'transilvania',
            point: new Point(45.6427, 25.5887),
            packages: [new Package(60, 40, 40, 7)],
            lines: [['cn' => '64041100', 'name' => 'Încălțăminte', 'qty' => 8, 'unit' => 'PR', 'netKg' => $grossKg * 0.9, 'grossKg' => $grossKg, 'valueLei' => 900]],
        );
    }
}
