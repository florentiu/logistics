<?php

namespace Tms\Inbound;

/**
 * Drumul unei sosiri: anunțată de furnizor (aviz), camionul la poartă, la rampă pentru
 * descărcare, recepționată (cu sau fără diferențe), plecată. Un aviz se poate anula
 * cât camionul n-a ajuns.
 */
enum ArrivalStatus: string
{
    case Scheduled = 'scheduled';
    case AtGate    = 'at_gate';
    case Unloading = 'unloading';
    case Received  = 'received';
    case Departed  = 'departed';
    case Cancelled = 'cancelled';

    public function title(): string
    {
        return match ($this) {
            self::Scheduled => 'Programată',
            self::AtGate    => 'La poartă',
            self::Unloading => 'În descărcare',
            self::Received  => 'Recepționată',
            self::Departed  => 'Plecată',
            self::Cancelled => 'Anulată',
        };
    }

    /** Culoarea stării: accent (la rampă), warning (așteaptă), success, sau neutră (''). */
    public function tone(): string
    {
        return match ($this) {
            self::AtGate    => 'warning',
            self::Unloading => 'accent',
            self::Received  => 'success',
            self::Scheduled, self::Departed, self::Cancelled => '',
        };
    }

    /** Camionul e în curte (la poartă sau la rampă)? */
    public function onSite(): bool
    {
        return $this === self::AtGate || $this === self::Unloading;
    }
}
