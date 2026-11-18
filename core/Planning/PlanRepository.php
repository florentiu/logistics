<?php

namespace Tms\Planning;

use DateTimeImmutable;
use Tms\Transport\Method;
use Tms\Transport\OrderTransport;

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

    /**
     * Transportul confirmat al comenzilor date (din orice zi).
     *
     * @param list<string> $orderNumbers
     *
     * @return array<string, OrderTransport>
     */
    public function confirmedTransport(array $orderNumbers): array;

    /** @return list<string> numerele comenzilor confirmate cu metoda dată */
    public function confirmedNumbersWithMethod(Method $method): array;
}
