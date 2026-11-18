<?php

namespace Tms\Fleet;

/** Mașinile flotei proprii. Implementările dau rândurile prin Vehicle::fromRow. */
interface FleetRepository
{
    /**
     * În ordinea din flotă.
     *
     * @return list<Vehicle>
     */
    public function all(): array;
}
