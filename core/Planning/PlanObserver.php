<?php

namespace Tms\Planning;

/**
 * Cine vrea să afle când se confirmă planul zilei (Observer). Planificarea nu știe
 * cine ascultă: modulele se înscriu singure (de exemplu Expedieri, care face câte o
 * expediere pentru fiecare comandă trimisă printr-un transportator).
 */
interface PlanObserver
{
    /** Planul zilei tocmai a fost confirmat (planul confirmat, cu ora confirmării). */
    public function confirmed(DayPlan $day): void;
}
