<?php

namespace Tms\Planning;

/** Unde intră o comandă într-o cursă (poziția între opriri) și câți km adaugă. */
final readonly class Insertion
{
    public function __construct(public float $extraKm, public int $position)
    {
    }
}
