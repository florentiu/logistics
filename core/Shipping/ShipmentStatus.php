<?php

namespace Tms\Shipping;

/**
 * Starea unei expedieri și trecerile permise (o mașină de stări). Transportatorii
 * își traduc stările în acestea (Innoship are peste 40), deci paginile nu depind de
 * niciun furnizor.
 *
 *   De expediat → AWB generat → Predată → În tranzit → În livrare → Livrată
 *                       ↘ (AWB anulat: înapoi la De expediat)   ↘ Problemă / Returnată
 *   Anulată, Livrată și Returnată sunt finale.
 */
enum ShipmentStatus: string
{
    case Ready          = 'ready';
    case Booked         = 'booked';
    case HandedOver     = 'handed_over';
    case InTransit      = 'in_transit';
    case OutForDelivery = 'out_for_delivery';
    case Issue          = 'issue';
    case Delivered      = 'delivered';
    case Returned       = 'returned';
    case Cancelled      = 'cancelled';

    /** O singură expediere („Predată curierului”). */
    public function title(): string
    {
        return match ($this) {
            self::Ready          => 'De expediat',
            self::Booked         => 'AWB generat',
            self::HandedOver     => 'Predată curierului',
            self::InTransit      => 'În tranzit',
            self::OutForDelivery => 'În livrare',
            self::Issue          => 'Problemă',
            self::Delivered      => 'Livrată',
            self::Returned       => 'Returnată',
            self::Cancelled      => 'Anulată',
        };
    }

    /** În meniul de stări (mai multe expedieri: „Predate”). */
    public function menuTitle(): string
    {
        return match ($this) {
            self::HandedOver => 'Predate',
            self::Issue      => 'Probleme',
            self::Delivered  => 'Livrate',
            self::Returned   => 'Returnate',
            self::Cancelled  => 'Anulate',
            default          => $this->title(),
        };
    }

    /** Culoarea stării: accent (pe drum), success, warning, danger sau neutră (''). */
    public function tone(): string
    {
        return match ($this) {
            self::Booked, self::HandedOver, self::InTransit, self::OutForDelivery => 'accent',
            self::Issue     => 'danger',
            self::Delivered => 'success',
            self::Returned  => 'warning',
            self::Ready, self::Cancelled => '',
        };
    }

    /**
     * Stările în care poate trece. Transportatorii pot sări pași (din AWB generat
     * direct în tranzit), deci sunt permise și salturile înainte.
     *
     * @return list<self>
     */
    public function next(): array
    {
        return match ($this) {
            self::Ready          => [self::Booked, self::Cancelled],
            self::Booked         => [self::Ready, self::HandedOver, self::InTransit, self::OutForDelivery, self::Issue, self::Delivered, self::Returned, self::Cancelled],
            self::HandedOver     => [self::InTransit, self::OutForDelivery, self::Issue, self::Delivered, self::Returned],
            self::InTransit      => [self::OutForDelivery, self::Issue, self::Delivered, self::Returned],
            self::OutForDelivery => [self::InTransit, self::Issue, self::Delivered, self::Returned],
            self::Issue          => [self::InTransit, self::OutForDelivery, self::Delivered, self::Returned, self::Cancelled],
            self::Delivered, self::Returned, self::Cancelled => [],
        };
    }

    public function canMoveTo(self $to): bool
    {
        return in_array($to, $this->next(), true);
    }

    public function isFinal(): bool
    {
        return $this->next() === [];
    }
}
