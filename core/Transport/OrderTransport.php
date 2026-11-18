<?php

namespace Tms\Transport;

/**
 * Ce știm despre transportul unei comenzi:
 *  - pleacă printr-o metodă (din planul de azi sau dintr-un plan confirmat);
 *  - a intrat după ora limită, deci intră în planul de mâine;
 *  - nu știm (planul zilei ei nu a fost confirmat).
 */
final readonly class OrderTransport
{
    /** Cheia pentru „mâine” în API și în filtrul paginii Comenzi. */
    public const TOMORROW = 'maine';

    private function __construct(public ?Method $method, public bool $tomorrow, public string $reason)
    {
    }

    public static function by(Method $method, string $reason): self
    {
        return new self($method, false, $reason);
    }

    /** @param string $cutoff ora limită (HH:MM) */
    public static function tomorrow(string $cutoff): self
    {
        return new self(null, true, "Intrată după {$cutoff} → planul de mâine");
    }

    public static function unknown(): self
    {
        return new self(null, false, 'Planul zilei nu a fost confirmat');
    }

    public function isKnown(): bool
    {
        return $this->method !== null || $this->tomorrow;
    }

    /** Cheia din API, din filtru și de pe foaie: metoda, „maine” sau null dacă nu știm. */
    public function key(): ?string
    {
        return $this->tomorrow ? self::TOMORROW : $this->method?->value;
    }

    /** @return array{method: ?string, reason: string} */
    public function toArray(): array
    {
        return ['method' => $this->key(), 'reason' => $this->reason];
    }

    /** @return array<string, string> filtrul din pagina Comenzi: cheie → titlu */
    public static function filters(): array
    {
        return Method::titles() + [self::TOMORROW => 'Pentru mâine'];
    }
}
