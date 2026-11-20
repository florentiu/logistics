<?php

namespace Tms\History;

/** Ce s-a făcut: acțiunile din plan, de pe foi, din expedieri, din sosiri și din depozit (culegere, încărcare), care rămân în istoric. */
enum Action: string
{
    case PlanMove          = 'plan.move';
    case PlanMovesCleared  = 'plan.moves_cleared';
    case PlanConfirmed     = 'plan.confirmed';
    case LabelCorrected    = 'label.corrected';
    case LabelReset        = 'label.reset';
    case ShipmentsCreated  = 'shipment.created';
    case ShipmentBooked    = 'shipment.booked';
    case ShipmentStatus    = 'shipment.status';
    case ArrivalCheckedIn  = 'arrival.checked_in';
    case ArrivalDocked     = 'arrival.docked';
    case ArrivalReceived   = 'arrival.received';
    case ArrivalDeparted   = 'arrival.departed';
    case ArrivalCancelled  = 'arrival.cancelled';
    case ArrivalResolved   = 'arrival.resolved';
    case StockPutaway      = 'stock.putaway';
    case LocationBlocked   = 'location.blocked';
    case LocationUnblocked = 'location.unblocked';
    case PickDone          = 'pick.done';
    case PickRefilled      = 'pick.refilled';
    case PickLoaded        = 'pick.loaded';
    case LoadDone          = 'load.done';

    public function title(): string
    {
        return match ($this) {
            self::PlanMove          => 'Mutare',
            self::PlanMovesCleared  => 'Mutări anulate',
            self::PlanConfirmed     => 'Plan confirmat',
            self::LabelCorrected    => 'Foaie corectată',
            self::LabelReset        => 'Corecturi șterse',
            self::ShipmentsCreated  => 'Expedieri create',
            self::ShipmentBooked    => 'AWB introdus',
            self::ShipmentStatus    => 'Stare expediere',
            self::ArrivalCheckedIn  => 'Camion la poartă',
            self::ArrivalDocked     => 'Camion la rampă',
            self::ArrivalReceived   => 'Recepție',
            self::ArrivalDeparted   => 'Camion plecat',
            self::ArrivalCancelled  => 'Aviz anulat',
            self::ArrivalResolved   => 'Diferențe lămurite',
            self::StockPutaway      => 'Depozitare',
            self::LocationBlocked   => 'Locație blocată',
            self::LocationUnblocked => 'Locație deblocată',
            self::PickDone          => 'Comandă culeasă',
            self::PickRefilled      => 'Lipsuri completate',
            self::PickLoaded        => 'Comandă încărcată',
            self::LoadDone          => 'Încărcare',
        };
    }
}
