<?php

use Tests\Support\FakeHttp;
use Tests\Support\InMemory\InMemoryOrders;
use Tests\Support\InMemory\InMemoryTms;
use Tests\Support\TestData;
use Tests\TestCase;
use Tms\History\Action;
use Tms\Planning\MoveTarget;
use Tms\Settings\Settings;
use Tms\Shared\FixedClock;
use Tms\Shipping\Gateway\Gateways;
use Tms\Shipping\Gateway\TrackingUpdate;
use Tms\Shipping\Innoship\InnoshipConfig;
use Tms\Shipping\Innoship\InnoshipGateway;
use Tms\Shipping\InvalidTransition;
use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentEvent;
use Tms\Shipping\ShipmentStatus as S;
use Tms\Shipping\ShippingService;
use Tms\Transport\Carrier;
use Tms\Transport\Method;

/**
 * Expedierile cu un transportator legat de Innoship (server simulat): AWB-ul se
 * generează prin API, anularea ajunge la Innoship, iar stările vin de la ei.
 *
 * @internal
 */
final class ShippingIntegrationTest extends TestCase
{
    use InMemoryTms;

    private FakeHttp $http;

    protected function setUp(): void
    {
        parent::setUp();
        $this->http = new FakeHttp();
        $http       = $this->http;
        // comenzile au telefon (vine din ERP); „curier” e legat de Innoship
        $this->memOrders   = new InMemoryOrders(array_map(static fn (array $o) => $o + ['phone' => '0722000000'], TestData::orders()));
        $this->memGateways = new Gateways(['innoship' => static fn (Carrier $c) => new InnoshipGateway($http, new InnoshipConfig('cheie', (string) ($c->options['location'] ?? ''), null, 1, 'https://api.test', 'https://query.test'))]);
    }

    public function testTheAwbIsGeneratedThroughTheIntegration(): void
    {
        [$shipping, $curier, $platforma] = $this->confirmedWithInnoship();
        $this->http->on('POST', '/api/Order', 201, ['courierShipmentId' => '987654321', 'courier' => 3, 'trackPageUrl' => 'https://track.test/987654321']);

        $booked = $shipping->generate($curier->id);
        $this->assertSame([S::Booked, '987654321', 'https://track.test/987654321', '3'], [$booked->status, $booked->awb, $booked->trackingUrl, $booked->externalRef]);
        $this->assertSame('DEP-1', $this->http->requests[0]['json']['externalClientLocation']);
        $last = $shipping->events($curier->id)[1];
        $this->assertSame([S::Booked, 'AWB 987654321 generat de Curier', ShipmentEvent::CARRIER], [$last->status, $last->note, $last->source]);
        $this->assertSame(Action::ShipmentBooked, $this->memHistory->all()[array_key_last($this->memHistory->all())]->action);

        // la Curier AWB-ul nu se mai scrie de mână; la Platformă (manual) nu se generează
        $this->assertRefused(static fn () => $shipping->book($curier->id, 'AWB1234'), 'îl generează integrarea');
        $this->assertRefused(static fn () => $shipping->generate($platforma->id), 'nu are integrare');
        $this->assertRefused(static fn () => $shipping->generate($curier->id), 'doar când e „De expediat”');
    }

    public function testCancellingTheAwbAlsoCancelsItAtInnoship(): void
    {
        [$shipping, $curier] = $this->confirmedWithInnoship();
        $this->http->on('POST', '/api/Order', 201, ['courierShipmentId' => '987654321', 'courier' => 3])
            ->on('DELETE', '/api/Order/3/awb/987654321', 200, ['success' => true]);
        $shipping->generate($curier->id);

        $back = $shipping->changeStatus($curier->id, S::Ready);
        $this->assertSame([S::Ready, null, null], [$back->status, $back->awb, $back->externalRef]);
        $this->assertSame('DELETE', $this->http->requests[1]['method']);
    }

    public function testStatusesComeFromTheCarrierAndLateOnesAreIgnored(): void
    {
        [$shipping, $curier] = $this->confirmedWithInnoship();
        $this->http->on('POST', '/api/Order', 201, ['courierShipmentId' => '987654321', 'courier' => 3])
            ->on('POST', '/api/Track/by-awb/with-return', 200, [['shipmentAwb' => '987654321', 'currentStatusId' => 20, 'currentStatus' => 'In Transit']]);
        $shipping->generate($curier->id);

        $this->assertSame(1, $shipping->track());
        $this->assertSame(0, $shipping->track()); // aceeași stare: nimic nou

        $changed = $shipping->apply([
            new TrackingUpdate('987654321', S::Delivered, null, 'Delivered'),
            new TrackingUpdate('987654321', S::InTransit, null, 'In Transit'), // venită târziu, după livrare
            new TrackingUpdate('000', S::Delivered),                          // nu e un AWB al nostru
        ]);
        $this->assertSame(1, $changed);
        $events = $shipping->events($curier->id);
        $this->assertSame(['ready', 'booked', 'in_transit', 'delivered'], array_map(static fn ($e) => $e->status->value, $events));
        $this->assertSame([ShipmentEvent::CARRIER, 'Delivered'], [$events[3]->source, $events[3]->note]);
    }

    public function testWithoutAPhoneTheCourierIsNotAsked(): void
    {
        $this->memOrders = new InMemoryOrders(TestData::orders()); // fără telefon
        [$shipping, $curier] = $this->confirmedWithInnoship();

        $this->assertRefused(static fn () => $shipping->generate($curier->id), 'nu are telefon de contact');
        $this->assertSame([], $this->http->requests); // Innoship nici nu a fost întrebat
    }

    /** @return array{0: ShippingService, 1: Shipment, 2: Shipment} curierul pe Innoship, plan confirmat; o expediere la curier, una la platformă */
    private function confirmedWithInnoship(): array
    {
        $service  = $this->memService();
        $carriers = Settings::DEFAULTS['carriers'];
        $carriers[1] += ['options' => ['location' => 'DEP-1']];
        $carriers[1]['integration'] = 'innoship';
        $service->saveSettings(Settings::fromArray(['carriers' => $carriers]));
        $service->move($service->plan()->plan->numbers(Method::Neplanificat), MoveTarget::carrier('curier'));
        $service->confirm();

        $all = $this->memShipments->all();
        $by  = static fn (string $carrier) => current(array_filter($all, static fn (Shipment $s) => $s->carrierId === $carrier));

        return [$this->memShipping(new FixedClock(new DateTimeImmutable('2026-11-19 09:00:00'))), $by('curier'), $by('platforma')];
    }

    private function assertRefused(Closure $action, string $message): void
    {
        try {
            $action();
            $this->fail("Trebuia să oprească: {$message}");
        } catch (InvalidTransition $e) {
            $this->assertStringContainsString($message, $e->getMessage());
        }
    }
}
