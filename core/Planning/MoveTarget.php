<?php

namespace Tms\Planning;

use Stringable;
use Tms\Transport\Method;

/**
 * Unde a mutat dispecerul o comandă: o metodă („curier”) sau o anumită mașină
 * din flota proprie („vehicle:v1”). Se salvează ca text.
 */
final readonly class MoveTarget implements Stringable
{
    private const VEHICLE = 'vehicle:';

    private function __construct(public Method $method, public ?string $vehicleId = null)
    {
    }

    public static function method(Method $method): self
    {
        return new self($method);
    }

    public static function vehicle(string $id): self
    {
        return new self(Method::Flota, $id);
    }

    /** Din textul salvat („curier”, „vehicle:v1”); null dacă nu e o destinație. */
    public static function parse(string $value): ?self
    {
        if (str_starts_with($value, self::VEHICLE)) {
            $id = substr($value, strlen(self::VEHICLE));

            return $id !== '' ? self::vehicle($id) : null;
        }
        $method = Method::tryFrom($value);

        return $method !== null ? self::method($method) : null;
    }

    public function __toString(): string
    {
        return $this->vehicleId !== null ? self::VEHICLE . $this->vehicleId : $this->method->value;
    }
}
