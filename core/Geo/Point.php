<?php

namespace Tms\Geo;

/** Un punct pe hartă. */
final readonly class Point
{
    public function __construct(public float $lat, public float $lng)
    {
    }

    /** @param array{lat: float|string, lng: float|string} $point */
    public static function of(array $point): self
    {
        return new self((float) $point['lat'], (float) $point['lng']);
    }

    /** Cheia punctului: "lat,lng" cu 5 zecimale (~1 m). */
    public function key(): string
    {
        return sprintf('%.5f,%.5f', $this->lat, $this->lng);
    }

    /** @return array{lat: float, lng: float} */
    public function toArray(): array
    {
        return ['lat' => $this->lat, 'lng' => $this->lng];
    }
}
