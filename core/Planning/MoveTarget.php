<?php

namespace Tms\Planning;

use Stringable;
use Tms\Transport\Carrier;
use Tms\Transport\Method;

/**
 * Unde a mutat dispecerul o comandă: neplanificată, în flotă, pe o anumită mașină
 * („vehicle:v1”) sau la un transportator (cheia lui, „platforma”). Se salvează ca text.
 */
final readonly class MoveTarget implements Stringable
{
    private const VEHICLE = 'vehicle:';

    private function __construct(public Method $method, public ?string $vehicleId = null, public ?string $carrierId = null)
    {
    }

    /** Neplanificată sau în flotă (pentru curierat: carrier). */
    public static function method(Method $method): self
    {
        return new self($method);
    }

    public static function vehicle(string $id): self
    {
        return new self(Method::Flota, $id);
    }

    public static function carrier(string $id): self
    {
        return new self(Method::Curierat, null, $id);
    }

    /** Din textul salvat („flota”, „vehicle:v1”, „curier”); null dacă nu e o destinație. */
    public static function parse(string $value): ?self
    {
        if (str_starts_with($value, self::VEHICLE)) {
            $id = substr($value, strlen(self::VEHICLE));

            return $id !== '' ? self::vehicle($id) : null;
        }
        $method = Method::tryFrom($value);
        if ($method !== null) {
            return $method !== Method::Curierat ? self::method($method) : null;
        }

        return Carrier::isValidId($value) ? self::carrier($value) : null;
    }

    public function __toString(): string
    {
        return $this->vehicleId !== null ? self::VEHICLE . $this->vehicleId : ($this->carrierId ?? $this->method->value);
    }
}
