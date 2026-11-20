<?php

namespace Tms\Transport;

/**
 * Ce știm despre transportul unei comenzi:
 *  - pleacă cu flota, printr-un transportator sau e neplanificată (din planul de azi
 *    sau dintr-un plan confirmat);
 *  - a intrat după ora limită, deci intră în planul de mâine;
 *  - nu știm (planul zilei ei nu a fost confirmat).
 */
final readonly class OrderTransport
{
    /** Cheia pentru „mâine” în API și în filtrul paginii Comenzi. */
    public const TOMORROW = 'maine';

    private function __construct(public ?Method $method, public ?Carrier $carrier, public bool $tomorrow, public string $reason)
    {
    }

    /** Cu flota sau neplanificată (pentru curierat: byCarrier). */
    public static function by(Method $method, string $reason): self
    {
        return new self($method, null, false, $reason);
    }

    public static function byCarrier(Carrier $carrier, string $reason): self
    {
        return new self(Method::Curierat, $carrier, false, $reason);
    }

    /** @param string $cutoff ora limită (HH:MM) */
    public static function tomorrow(string $cutoff): self
    {
        return new self(null, null, true, "Intrată după {$cutoff} → planul de mâine");
    }

    public static function unknown(): self
    {
        return new self(null, null, false, 'Planul zilei nu a fost confirmat');
    }

    public function isKnown(): bool
    {
        return $this->method !== null || $this->tomorrow;
    }

    /** Cheia din API, din filtru și de pe foaie: „flota”, transportatorul, „maine” sau null dacă nu știm. */
    public function key(): ?string
    {
        return $this->tomorrow ? self::TOMORROW : ($this->carrier->id ?? $this->method?->value);
    }

    /** Cum se numește, pentru oameni („Mașina proprie”, numele transportatorului). */
    public function label(): string
    {
        return $this->carrier->name ?? $this->method?->label() ?? '—';
    }

    /** Tokenul culorii din temă: „flota”, „neplanificat” sau al transportatorului („carrier-2”). */
    public function colorToken(): ?string
    {
        return $this->carrier?->colorToken() ?? $this->method?->value;
    }

    /** @return array{method: ?string, reason: string} */
    public function toArray(): array
    {
        return ['method' => $this->key(), 'reason' => $this->reason];
    }

    /** @return array<string, string> filtrul din pagina Comenzi: cheie → titlu */
    public static function filters(Carriers $carriers): array
    {
        $filters = [Method::Neplanificat->value => Method::Neplanificat->title(), Method::Flota->value => Method::Flota->title()];
        foreach ($carriers->list as $carrier) {
            $filters[$carrier->id] = $carrier->name;
        }

        return $filters + [self::TOMORROW => 'Pentru mâine'];
    }
}
