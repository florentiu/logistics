<?php

namespace Tms\Fleet;

/** Mașinile flotei proprii. */
interface FleetRepository
{
    /**
     * În ordinea din flotă.
     *
     * @return list<array{id: string, plate: string, type: string, cargo: array{l: int, w: int, h: int}, driver: string|null}>
     */
    public function all(): array;
}
