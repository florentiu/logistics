<?php

use Tests\Support\FakeHttp;
use Tests\TestCase;
use Tms\Shipping\Gateway\Address;
use Tms\Shipping\Gateway\GatewayException;
use Tms\Shipping\Gateway\ShipmentRequest;
use Tms\Shipping\Innoship\InnoshipConfig;
use Tms\Shipping\Innoship\InnoshipGateway;
use Tms\Shipping\Innoship\InnoshipStatus;
use Tms\Shipping\Shipment;
use Tms\Shipping\ShipmentStatus as S;

/**
 * Adaptorul Innoship pe un server simulat: cererile au forma din documentația lor
 * (adrese, antete, corp), răspunsurile devin AWB, etichetă și stări, iar erorile lor
 * ajung ca mesaje pentru oameni.
 *
 * @internal
 */
final class InnoshipTest extends TestCase
{
    private FakeHttp $http;

    protected function setUp(): void
    {
        parent::setUp();
        $this->http = new FakeHttp();
    }

    public function testBookingSendsTheOrderAsInnoshipExpectsAndReadsTheAwb(): void
    {
        $this->http->on('POST', '/api/Order', 201, ['courierShipmentId' => '1234567890', 'courier' => 3, 'trackPageUrl' => 'https://track.example/1234567890']);

        $booking = $this->gateway(courierId: null)->book($this->request());

        $this->assertSame(['1234567890', 'https://track.example/1234567890', '3'], [$booking->awb, $booking->trackingUrl, $booking->externalRef]);
        $sent = $this->http->requests[0];
        $this->assertSame(['POST', 'https://api.test/api/Order'], [$sent['method'], $sent['url']]);
        $this->assertSame(['X-Api-Key' => 'cheie-test', 'api-version' => '1.0', 'Accept' => 'application/json'], $sent['headers']);
        $this->assertArrayNotHasKey('courierId', $sent['json']); // fără curier: alege Innoship
        $this->assertSame([1, '2026-11-18', 'DEP-1', 'CMD-1', 'Sender'], [$sent['json']['serviceId'], $sent['json']['shipmentDate'], $sent['json']['externalClientLocation'], $sent['json']['externalOrderId'], $sent['json']['payment']]);
        $this->assertSame(['Client SRL', 'Constanța', 'CT', 'Str. Mării 3', '0722000000', 'RO'], [$sent['json']['addressTo']['name'], $sent['json']['addressTo']['localityName'], $sent['json']['addressTo']['countyName'], $sent['json']['addressTo']['addressText'], $sent['json']['addressTo']['phone'], $sent['json']['addressTo']['country']]);
        $this->assertSame([2, 13.5, 'Încălțăminte'], [$sent['json']['content']['parcelsCount'], $sent['json']['content']['totalWeight'], $sent['json']['content']['contents']]);
        $this->assertSame(['sequenceNo' => 2, 'size' => ['width' => 30, 'height' => 20, 'length' => 40], 'weight' => 4.5, 'type' => 'Parcel', 'reference1' => 'CMD-1-02'], $sent['json']['content']['parcels'][1]);

        $this->gateway(courierId: 7)->book($this->request());
        $this->assertSame(7, $this->http->requests[1]['json']['courierId']); // curierul ales în Setări
    }

    public function testInnoshipErrorsBecomeClearMessages(): void
    {
        $this->assertBookingFails(401, ['message' => 'Unauthorized'], 'cheia API nu e acceptată');
        $this->assertBookingFails(400, ['errors' => ['addressTo.phone' => ['Phone is required']]], 'Innoship nu a generat AWB-ul: Phone is required');
        $this->assertBookingFails(500, 'oops', 'eroare 500');
        $this->assertBookingFails(201, ['courier' => 3], 'nu a trimis AWB-ul');
        $this->http = new FakeHttp(); // nimic pus: serverul nu răspunde
        $this->expectExceptionMessage('serverul nu răspunde');
        $this->gateway()->book($this->request());
    }

    public function testLabelCancelAndTrackingUseTheCourierChosenAtBooking(): void
    {
        $booked = $this->shipment()->book('1234567890', new DateTimeImmutable())->linked('https://track.example', '3');
        $this->http->on('GET', '/api/Label/by-courier/3/awb/1234567890', 200, '%PDF-1.4 eticheta', 'application/pdf')
            ->on('DELETE', '/api/Order/3/awb/1234567890', 200, ['success' => true])
            ->on('POST', '/api/Track/by-awb/with-return', 200, [
                ['shipmentAwb' => '1234567890', 'currentStatusId' => 30, 'currentStatus' => 'Out for Delivery', 'history' => [['eventDate' => '2026-11-19T08:15:00Z']]],
                ['shipmentAwb' => '555', 'currentStatusId' => 90, 'currentStatus' => 'Custom'], // nu spune nimic despre colet
            ]);
        $gateway = $this->gateway();

        $label = $gateway->label($booked);
        $this->assertSame(['%PDF-1.4 eticheta', 'application/pdf', 'awb-1234567890.pdf'], [$label->content, $label->contentType, $label->filename]);
        $this->assertStringContainsString('format=A6', $this->http->requests[0]['url']);

        $gateway->cancel($booked);
        $this->assertSame('DELETE', $this->http->requests[1]['method']);

        $updates = $gateway->track([$booked]);
        $this->assertSame(['https://query.test/api/Track/by-awb/with-return', ['courier' => 3, 'awbList' => ['1234567890']]], [$this->http->requests[2]['url'], $this->http->requests[2]['json']]);
        $this->assertCount(1, $updates);
        $this->assertSame(['1234567890', S::OutForDelivery, 'Out for Delivery', '2026-11-19 10:15'], [$updates[0]->awb, $updates[0]->status, $updates[0]->note, $updates[0]->at?->format('Y-m-d H:i')]); // 08:15 UTC = 10:15, ora României

        $this->http->on('DELETE', '/api/Order/3/awb/1234567890', 200, ['success' => false, 'message' => 'Already picked up']);
        $this->expectExceptionMessage('Already picked up');
        $gateway->cancel($booked);
    }

    public function testInnoshipStatusesMapOntoOurs(): void
    {
        $this->assertSame(S::Booked, InnoshipStatus::toStatus(1));
        $this->assertSame(S::HandedOver, InnoshipStatus::toStatus(3));
        $this->assertSame(S::InTransit, InnoshipStatus::toStatus(20));
        $this->assertSame(S::Issue, InnoshipStatus::toStatus(36));   // Not Home
        $this->assertSame(S::Delivered, InnoshipStatus::toStatus(100));
        $this->assertSame(S::Returned, InnoshipStatus::toStatus(104));
        $this->assertSame(S::Cancelled, InnoshipStatus::toStatus(107));
        $this->assertNull(InnoshipStatus::toStatus(109));             // Tracking expired
        $this->assertNull(InnoshipStatus::toStatus(999));
    }

    private function assertBookingFails(int $status, array|string $body, string $message): void
    {
        $this->http->on('POST', '/api/Order', $status, $body);
        try {
            $this->gateway()->book($this->request());
            $this->fail("Trebuia să oprească: {$message}");
        } catch (GatewayException $e) {
            $this->assertStringContainsString($message, $e->getMessage());
        }
    }

    private function gateway(?int $courierId = null): InnoshipGateway
    {
        return new InnoshipGateway($this->http, new InnoshipConfig('cheie-test', 'DEP-1', $courierId, 1, 'https://api.test', 'https://query.test'));
    }

    private function shipment(): Shipment
    {
        return Shipment::ready('CMD-1', '2026-11-18', 'innoship', 2, new DateTimeImmutable('2026-11-18 19:00:00'));
    }

    private function request(): ShipmentRequest
    {
        return new ShipmentRequest(
            $this->shipment(),
            new Address('Firma Mea SRL', 'Firma Mea SRL', 'Str. Depozitului 1', 'București', 'B'),
            new Address('Client SRL', 'Client SRL', 'Str. Mării 3', 'Constanța', 'CT', '900001', '0722000000'),
            [['l' => 40, 'w' => 30, 'h' => 30, 'kg' => 9], ['l' => 40, 'w' => 30, 'h' => 20, 'kg' => 4.5]],
            'Încălțăminte',
        );
    }
}
