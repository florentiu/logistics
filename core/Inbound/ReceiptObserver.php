<?php

namespace Tms\Inbound;

/**
 * Cine vrea să afle când s-a recepționat o sosire (Observer). Sosirile nu știu cine
 * ascultă: modulele se înscriu singure (de exemplu Depozitul, care pune marfa bună în
 * zona de recepție, de unde se depozitează pe rafturi).
 */
interface ReceiptObserver
{
    /** Sosirea tocmai a fost recepționată (cu cantitățile primite și deteriorate pe produs). */
    public function received(Arrival $arrival): void;
}
