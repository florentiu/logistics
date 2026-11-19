<?php

namespace Tms\History;

/** Ce s-a făcut: acțiunile din plan și de pe foi care rămân în istoric. */
enum Action: string
{
    case PlanMove         = 'plan.move';
    case PlanMovesCleared = 'plan.moves_cleared';
    case PlanConfirmed    = 'plan.confirmed';
    case LabelCorrected   = 'label.corrected';
    case LabelReset       = 'label.reset';

    public function title(): string
    {
        return match ($this) {
            self::PlanMove         => 'Mutare',
            self::PlanMovesCleared => 'Mutări anulate',
            self::PlanConfirmed    => 'Plan confirmat',
            self::LabelCorrected   => 'Foaie corectată',
            self::LabelReset       => 'Corecturi șterse',
        };
    }
}
