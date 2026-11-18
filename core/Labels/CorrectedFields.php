<?php

namespace Tms\Labels;

/**
 * Câmpurile corectate de mână pentru o comandă sau pentru un colet: cheia din
 * LabelField → ce s-a scris. Câmpurile care nu (mai) există se lasă deoparte.
 */
final readonly class CorrectedFields
{
    /** @param array<string, mixed> $values */
    private function __construct(public array $values)
    {
    }

    /**
     * Doar câmpurile cunoscute, în ordinea în care vin.
     *
     * @param array<string, mixed> $values
     */
    public static function of(array $values): self
    {
        return new self(array_filter($values, static fn ($key) => LabelField::tryFrom((string) $key) !== null, ARRAY_FILTER_USE_KEY));
    }

    public static function none(): self
    {
        return new self([]);
    }

    public function isEmpty(): bool
    {
        return ! $this->values;
    }

    /** Aceste corecturi, completate cu cele din $other (la același câmp rămâne valoarea de aici). */
    public function plus(self $other): self
    {
        return new self($this->values + $other->values);
    }
}
