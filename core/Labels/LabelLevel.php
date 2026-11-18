<?php

namespace Tms\Labels;

/** Unde se aplică o corectură: pe toată comanda sau doar pe un colet. */
enum LabelLevel: string
{
    case Comanda = 'comanda';
    case Colet   = 'colet';

    /** Cheia sub care se păstrează corectura: „CMD-30337” sau „CMD-30337-03”. */
    public function keyFor(ParcelLabel $label): string
    {
        return match ($this) {
            self::Comanda => $label->orderNumber(),
            self::Colet   => $label->code(),
        };
    }
}
