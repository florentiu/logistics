<?php

namespace Tms\Orders;

/** Numerele de comandă: CMD-30001, CMD-30002, ... */
final class OrderNumber
{
    public const PREFIX = 'CMD-';
    public const FIRST  = 30001;

    /** Numărul pentru comanda care urmează după cea cu id-ul $lastId (0 = prima). */
    public static function next(int $lastId): string
    {
        return self::PREFIX . (self::FIRST + $lastId);
    }
}
