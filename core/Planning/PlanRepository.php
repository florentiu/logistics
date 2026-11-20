<?php

namespace Tms\Planning;

use DateTimeImmutable;

/**
 * Mutările dispecerului și planurile confirmate. Implementările transformă
 * rândurile în obiecte; ce nu se mai poate citi (de exemplu o destinație veche)
 * se lasă deoparte.
 */
interface PlanRepository
{
    /** @return array<string, MoveTarget> nr. comandă → unde a mutat-o dispecerul */
    public function moves(): array;

    public function saveMove(string $orderNumber, MoveTarget $target, DateTimeImmutable $at): void;

    public function deleteMove(string $orderNumber): void;

    public function clearMoves(): void;

    /** Când s-a confirmat planul zilei date (Y-m-d), sau null. */
    public function confirmedAt(string $planDate): ?DateTimeImmutable;

    /**
     * Înlocuiește ce s-a confirmat pentru ziua dată, într-o singură tranzacție.
     *
     * @param list<PlannedOrder> $orders
     */
    public function saveSnapshot(string $planDate, DateTimeImmutable $at, array $orders): void;

    /** Ziua dată nu mai e confirmată. */
    public function deleteSnapshot(string $planDate): void;

    /** Ultima zi cu plan confirmat (Y-m-d), cel târziu ziua dată, sau null. */
    public function lastConfirmedDay(string $until): ?string;

    /**
     * Ce s-a confirmat în ziua dată, rând cu rând (gol dacă ziua nu e confirmată).
     *
     * @return list<PlanItem>
     */
    public function confirmedItems(string $planDate): array;

    /**
     * Pe unde au fost confirmate comenzile date (din orice zi): coloana („flota”,
     * „platforma” …) și motivul.
     *
     * @param list<string> $orderNumbers
     *
     * @return array<string, array{lane: string, reason: string}>
     */
    public function confirmedLanes(array $orderNumbers): array;

    /** @return list<string> numerele comenzilor confirmate în coloana dată */
    public function confirmedNumbersIn(string $lane): array;
}
