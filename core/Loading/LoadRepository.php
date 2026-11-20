<?php

namespace Tms\Loading;

/** Încărcăturile încărcate, pe planuri. */
interface LoadRepository
{
    /** @return array<string, Loaded> ce s-a încărcat din planul zilei date (Y-m-d), după cheia încărcăturii */
    public function on(string $planDate): array;

    public function save(Loaded $loaded): void;
}
