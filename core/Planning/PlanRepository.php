<?php

namespace Tms\Planning;

/** Mutările dispecerului și planurile confirmate. */
interface PlanRepository
{
    /** @return array<string, string> nr. comandă → destinație ("flota", "vehicle:v1", ...) */
    public function moves(): array;

    public function saveMove(string $orderNumber, string $target, string $movedAt): void;

    public function deleteMove(string $orderNumber): void;

    public function clearMoves(): void;

    /** Când s-a confirmat planul zilei (Y-m-d H:i:s) sau null. */
    public function confirmedAt(string $planDate): ?string;

    /**
     * Înlocuiește ce s-a confirmat pentru ziua dată, într-o singură tranzacție.
     *
     * @param list<array{order_number: string, method: string, vehicle_id: ?string, stop: ?int, reason: string}> $items
     */
    public function saveSnapshot(string $planDate, string $confirmedAt, array $items): void;

    /** Ziua dată nu mai e confirmată. */
    public function deleteSnapshot(string $planDate): void;

    /**
     * Transportul confirmat al comenzilor date (din orice zi).
     *
     * @param list<string> $orderNumbers
     *
     * @return array<string, array{method: string, reason: string}>
     */
    public function confirmedTransport(array $orderNumbers): array;

    /** @return list<string> numerele comenzilor confirmate cu metoda dată */
    public function confirmedNumbersWithMethod(string $method): array;
}
