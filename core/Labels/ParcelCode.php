<?php

namespace Tms\Labels;

use Stringable;

/** Codul unui colet: numărul comenzii și al câtelea colet e („CMD-30337-03”). */
final readonly class ParcelCode implements Stringable
{
    public function __construct(public string $order, public int $n)
    {
    }

    public function __toString(): string
    {
        return sprintf('%s-%02d', $this->order, $this->n);
    }
}
