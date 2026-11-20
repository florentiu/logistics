<?php

namespace Tms\Warehouse;

/** Felul unei mișcări de stoc. */
enum MoveKind: string
{
    case Receipt  = 'receipt';  // marfa bună de la o recepție intră în zona de recepție
    case Putaway  = 'putaway';  // din zona de recepție pe un raft
    case Pick     = 'pick';     // de pe raft în zona de expediere, pentru o comandă
    case Dispatch = 'dispatch'; // din zona de expediere în camion: iese din depozit

    public function title(): string
    {
        return match ($this) {
            self::Receipt  => 'Intrare din recepție',
            self::Putaway  => 'Depozitare',
            self::Pick     => 'Culegere',
            self::Dispatch => 'Încărcare',
        };
    }
}
