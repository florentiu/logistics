<?php

namespace Tms\Warehouse;

/** Listele de culegere ale comenzilor. */
interface PickRepository
{
    public function find(int $id): ?Pick;

    public function forOrder(string $orderNumber): ?Pick;

    /**
     * Listele comenzilor date, după numărul comenzii (cele fără listă lipsesc).
     *
     * @param list<string> $orderNumbers
     *
     * @return array<string, Pick>
     */
    public function forOrders(array $orderNumbers): array;

    /**
     * Listele într-o stare, în ordinea în care au ajuns în ea: de cules după când s-au
     * făcut, la expediere după când s-au cules, încărcate după când s-au încărcat.
     *
     * @return list<Pick>
     */
    public function withStatus(PickStatus $status): array;

    /**
     * Ce e promis listelor încă de cules, pe raft și produs: nu se mai dă altei comenzi.
     *
     * @return array<string, float> „cod raft|SKU” → cantitate
     */
    public function reserved(): array;

    /** Salvează și o întoarce cu id (una nouă îl primește acum). */
    public function save(Pick $pick): Pick;
}
