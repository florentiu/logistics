<?php

namespace Tests\Support;

use Tms\Geo\Locations;
use Tms\Geo\Point;
use Tms\Orders\Order;
use Tms\Orders\Package;
use Tms\Planning\Assignment;
use Tms\Transport\Method;

/** Comenzi mici, scrise de mână, pentru testele regulilor (depozitul e în București). */
trait BuildsOrders
{
    /** O comandă în localitatea dată, cu $boxes colete (implicit cutii de 60 × 40 × 40 cm, 0,096 m³). */
    private static function order(string $number, string $city, int $boxes = 1, ?Package $package = null): Order
    {
        $place = Locations::city($city);

        return new Order(
            number: $number,
            receivedAt: '2026-11-18 10:00:00',
            client: "Client {$number}",
            clientCui: null,
            street: null,
            streetNo: null,
            postalCode: null,
            city: $place['name'],
            county: $place['county'],
            zone: $place['zone'],
            point: Point::of($place),
            packages: array_fill(0, $boxes, $package ?? new Package(60, 40, 40, 7)),
        );
    }

    private static function assignment(Order $order): Assignment
    {
        return new Assignment($order, 0, false, false, null, Method::Flota, null, '');
    }

    private static function depot(): Point
    {
        return Point::of(Locations::city('București'));
    }
}
